// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Lifetime;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Lifetime;

/// <summary>Checks bounded, exact-once outcome delivery independently of resource completion and release.</summary>
public sealed class SubmissionParticipantTests
{
    /// <summary>Rejects invalid participant limits before any recording or enlistment can begin.</summary>
    /// <param name="capacity">An invalid maximum number of participants in one recording.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void ParticipantCapacityMustBePositive(int capacity)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SubmissionResourceRetirement(1, capacity));
    }

    /// <summary>Successful submission notifies participants without treating execution acceptance as resource completion.</summary>
    [Fact]
    public void SubmittedOutcomeDoesNotProvideCompletionProof()
    {
        var owner = new SubmissionResourceRetirement(1);
        var resource = new SubmissionRetirementTestResource();
        var participant = new SubmissionTestParticipant();
        owner.BeginRecording();
        owner.Retain(resource, "submitted resource");
        owner.Enlist(participant);
        owner.MarkSubmissionPossible();
        Assert.Empty(participant.Outcomes);
        Assert.False(owner.HasRecording);
        owner.ReportSubmission(SubmissionOutcome.Submitted);
        Assert.Equal([SubmissionOutcome.Submitted], participant.Outcomes);
        owner.ReleaseCompleted(ulong.MaxValue - 1);
        Assert.Equal(0, resource.Attempts);
        Assert.True(owner.HasPending);
        owner.AssociateUnfenced(17);
        owner.ReleaseCompleted(16);
        Assert.Equal(0, resource.Attempts);
        owner.ReleaseCompleted(17);
        Assert.Equal(1, resource.SuccessfulReleases);
        Assert.Equal([SubmissionOutcome.Submitted], participant.Outcomes);
    }

    /// <summary>Definite abandonment closes the recording and notifies participants before a later resource release pass.</summary>
    [Fact]
    public void AbandonmentNotifiesBeforeResourcesAreReleased()
    {
        var owner = new SubmissionResourceRetirement(1);
        var resource = new SubmissionRetirementTestResource();
        var participant = new SubmissionTestParticipant(_ =>
        {
            Assert.False(owner.HasRecording);
            Assert.True(owner.HasPending);
            Assert.Equal(1, owner.PendingResourceCount);
            Assert.Equal(0, resource.Attempts);
        });
        owner.BeginRecording();
        owner.Retain(resource, "unsubmitted resource");
        owner.Enlist(participant);
        owner.AbandonRecording();
        Assert.Equal([SubmissionOutcome.DefinitelyAbandoned], participant.Outcomes);
        Assert.Equal(0, resource.Attempts);
        owner.ReleaseCompleted(0);
        Assert.Equal(1, resource.SuccessfulReleases);
        Assert.Equal([SubmissionOutcome.DefinitelyAbandoned], participant.Outcomes);
    }

    /// <summary>An uncertain submission notifies once while its resources remain retained until explicit retirement.</summary>
    [Fact]
    public void UncertainOutcomeRetainsResourcesUntilRetirement()
    {
        var owner = new SubmissionResourceRetirement(1);
        var resource = new SubmissionRetirementTestResource();
        var participant = new SubmissionTestParticipant();
        owner.BeginRecording();
        owner.Retain(resource, "unknown execution state");
        owner.Enlist(participant);
        owner.MarkSubmissionPossible();
        owner.ReportSubmission(SubmissionOutcome.SubmissionUncertain);
        owner.ReleaseCompleted(ulong.MaxValue - 1);
        Assert.Equal([SubmissionOutcome.SubmissionUncertain], participant.Outcomes);
        Assert.Equal(0, resource.Attempts);
        owner.ReleaseAllAfterRetirement();
        Assert.Equal(1, resource.SuccessfulReleases);
        Assert.Equal([SubmissionOutcome.SubmissionUncertain], participant.Outcomes);
    }

    /// <summary>
    ///     Invalid transitions cannot detach participants, abandon possible execution, or bypass the required outcome
    ///     report.
    /// </summary>
    [Fact]
    public void InvalidTransitionsPreservePendingNotification()
    {
        var owner = new SubmissionResourceRetirement(1);
        var participant = new SubmissionTestParticipant();
        Assert.Throws<InvalidOperationException>(() => owner.Enlist(participant));
        Assert.Throws<InvalidOperationException>(() => owner.ReportSubmission(SubmissionOutcome.Submitted));
        owner.BeginRecording();
        Assert.Throws<ArgumentNullException>(() => owner.Enlist(null!));
        owner.Enlist(participant);
        Assert.Throws<InvalidOperationException>(() => owner.ReportSubmission(SubmissionOutcome.Submitted));
        Assert.True(owner.HasRecording);
        owner.MarkSubmissionPossible();
        Assert.Throws<InvalidOperationException>(() => owner.Enlist(participant));
        Assert.Throws<InvalidOperationException>(owner.BeginRecording);
        Assert.Throws<InvalidOperationException>(() => owner.AssociateUnfenced(1));
        Assert.Throws<InvalidOperationException>(owner.AbandonRecording);
        Assert.Throws<ArgumentOutOfRangeException>(() => owner.ReportSubmission(SubmissionOutcome.DefinitelyAbandoned));
        Assert.Throws<ArgumentOutOfRangeException>(() => owner.ReportSubmission((SubmissionOutcome)123));
        Assert.Empty(participant.Outcomes);
        owner.ReportSubmission(SubmissionOutcome.Submitted);
        Assert.Equal([SubmissionOutcome.Submitted], participant.Outcomes);
        Assert.Throws<InvalidOperationException>(() => owner.ReportSubmission(SubmissionOutcome.SubmissionUncertain));
        owner.BeginRecording();
        owner.AbandonRecording();
        Assert.Equal([SubmissionOutcome.Submitted], participant.Outcomes);
    }

    /// <summary>Reference deduplication neither invokes hostile user equality nor merges distinct participants.</summary>
    [Fact]
    public void EnlistmentDeduplicatesByReferenceIdentity()
    {
        var owner = new SubmissionResourceRetirement(1, 2);
        var first = new SubmissionHostileEqualityParticipant();
        var second = new SubmissionHostileEqualityParticipant();
        owner.BeginRecording();
        owner.Enlist(first);
        owner.Enlist(first);
        owner.Enlist(second);
        owner.Enlist(first);
        owner.Enlist(second);
        owner.AbandonRecording();
        Assert.Equal([SubmissionOutcome.DefinitelyAbandoned], first.Outcomes);
        Assert.Equal([SubmissionOutcome.DefinitelyAbandoned], second.Outcomes);
    }

    /// <summary>
    ///     The participant limit is independent of resource capacity, permits duplicate enlistment, and resets for a
    ///     later recording.
    /// </summary>
    [Fact]
    public void ParticipantCapacityRejectsOnlyNewParticipants()
    {
        var owner = new SubmissionResourceRetirement(1, 1);
        var resource = new SubmissionRetirementTestResource();
        var accepted = new SubmissionTestParticipant();
        var rejected = new SubmissionTestParticipant();
        owner.BeginRecording();
        owner.Retain(resource, "resource capacity is full");
        owner.Enlist(accepted);
        owner.Enlist(accepted);
        Assert.Throws<InvalidOperationException>(() => owner.Enlist(rejected));
        owner.AbandonRecording();
        Assert.Equal([SubmissionOutcome.DefinitelyAbandoned], accepted.Outcomes);
        Assert.Empty(rejected.Outcomes);
        owner.BeginRecording();
        owner.Enlist(rejected);
        owner.MarkSubmissionPossible();
        owner.ReportSubmission(SubmissionOutcome.Submitted);
        Assert.Equal([SubmissionOutcome.Submitted], rejected.Outcomes);
        Assert.Equal([SubmissionOutcome.DefinitelyAbandoned], accepted.Outcomes);
        owner.ReleaseCompleted(0);
        Assert.Equal(1, resource.SuccessfulReleases);
    }

    /// <summary>The same participant can observe later recordings after its earlier notification has been detached.</summary>
    [Fact]
    public void ParticipantCanEnlistAgainForALaterRecording()
    {
        var owner = new SubmissionResourceRetirement(1, 1);
        var participant = new SubmissionTestParticipant();
        owner.BeginRecording();
        owner.Enlist(participant);
        owner.AbandonRecording();
        owner.BeginRecording();
        owner.Enlist(participant);
        owner.MarkSubmissionPossible();
        owner.ReportSubmission(SubmissionOutcome.Submitted);
        Assert.Equal([SubmissionOutcome.DefinitelyAbandoned, SubmissionOutcome.Submitted], participant.Outcomes);
    }

    /// <summary>
    ///     Every participant receives its outcome once despite independent failures, and subsequent cleanup never retries
    ///     notifications.
    /// </summary>
    /// <param name="outcome">The valid classification whose notification fails.</param>
    [Theory]
    [InlineData(SubmissionOutcome.Submitted)]
    [InlineData(SubmissionOutcome.SubmissionUncertain)]
    [InlineData(SubmissionOutcome.DefinitelyAbandoned)]
    public void IndependentFailuresNotifyEveryoneExactlyOnce(SubmissionOutcome outcome)
    {
        var owner = new SubmissionResourceRetirement(1);
        var resource = new SubmissionRetirementTestResource();
        var firstFailure = new IOException("first participant failed");
        var lastFailure = new InvalidDataException("last participant failed");
        var first = new SubmissionTestParticipant(_ => throw firstFailure);
        var healthy = new SubmissionTestParticipant();
        var last = new SubmissionTestParticipant(_ => throw lastFailure);
        owner.BeginRecording();
        owner.Retain(resource, "retained through notification failure");
        owner.Enlist(first);
        owner.Enlist(healthy);
        owner.Enlist(last);
        AggregateException failure;
        if (outcome == SubmissionOutcome.DefinitelyAbandoned)
        {
            failure = Assert.Throws<AggregateException>(owner.AbandonRecording);
        }
        else
        {
            owner.MarkSubmissionPossible();
            failure = Assert.Throws<AggregateException>(() => owner.ReportSubmission(outcome));
        }

        Assert.Contains(firstFailure, failure.Flatten().InnerExceptions);
        Assert.Contains(lastFailure, failure.Flatten().InnerExceptions);
        Assert.Equal(2, failure.Flatten().InnerExceptions.Count);
        Assert.Equal([outcome], first.Outcomes);
        Assert.Equal([outcome], healthy.Outcomes);
        Assert.Equal([outcome], last.Outcomes);
        Assert.False(owner.HasRecording);
        Assert.Equal(0, resource.Attempts);
        Assert.Throws<InvalidOperationException>(() => owner.ReportSubmission(SubmissionOutcome.Submitted));
        owner.BeginRecording();
        owner.AbandonRecording();
        owner.ReleaseAllAfterRetirement();
        Assert.Equal(1, resource.SuccessfulReleases);
        Assert.Equal([outcome], first.Outcomes);
        Assert.Equal([outcome], healthy.Outcomes);
        Assert.Equal([outcome], last.Outcomes);
    }

    /// <summary>
    ///     Outcome callbacks may read status but cannot recursively change any recording, submission, registration, or
    ///     release state.
    /// </summary>
    /// <param name="outcome">The classification used to invoke the callback.</param>
    [Theory]
    [InlineData(SubmissionOutcome.Submitted)]
    [InlineData(SubmissionOutcome.SubmissionUncertain)]
    [InlineData(SubmissionOutcome.DefinitelyAbandoned)]
    public void NotificationCallbacksRejectEveryMutatingOperation(SubmissionOutcome outcome)
    {
        var owner = new SubmissionResourceRetirement(2);
        var retained = new SubmissionRetirementTestResource();
        var rejected = new SubmissionRetirementTestResource();
        var rejectedParticipant = new SubmissionTestParticipant();
        var errors = new List<Exception?>();
        var participant = new SubmissionTestParticipant(_ =>
        {
            Assert.False(owner.HasRecording);
            Assert.True(owner.HasPending);
            Assert.Equal(1, owner.PendingResourceCount);
            errors.Add(Record.Exception(owner.BeginRecording));
            errors.Add(Record.Exception(() => owner.Retain(rejected, "reentrant resource")));
            errors.Add(Record.Exception(() => owner.Enlist(rejectedParticipant)));
            errors.Add(Record.Exception(owner.MarkSubmissionPossible));
            errors.Add(Record.Exception(() => owner.ReportSubmission(SubmissionOutcome.Submitted)));
            errors.Add(Record.Exception(() => owner.AssociateUnfenced(1)));
            errors.Add(Record.Exception(owner.AbandonRecording));
            errors.Add(Record.Exception(() => owner.ReleaseCompleted(0)));
            errors.Add(Record.Exception(owner.ReleaseAllAfterRetirement));
        });
        owner.BeginRecording();
        owner.Retain(retained, "recording resource");
        owner.Enlist(participant);
        if (outcome == SubmissionOutcome.DefinitelyAbandoned)
        {
            owner.AbandonRecording();
        }
        else
        {
            owner.MarkSubmissionPossible();
            owner.ReportSubmission(outcome);
        }

        Assert.Equal(9, errors.Count);
        Assert.All(errors, error => Assert.IsType<InvalidOperationException>(error));
        Assert.Equal([outcome], participant.Outcomes);
        Assert.Empty(rejectedParticipant.Outcomes);
        Assert.Equal(0, rejected.Attempts);
        Assert.Equal(0, retained.Attempts);
        owner.ReleaseAllAfterRetirement();
        Assert.Equal(1, retained.SuccessfulReleases);
        Assert.Equal([outcome], participant.Outcomes);
        rejected.Dispose();
    }

    /// <summary>
    ///     Explicit retirement classifies outstanding notifications and still attempts every resource release after
    ///     callback failures.
    /// </summary>
    /// <param name="submissionPossible">Whether native execution could have started before retirement was proved.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TerminalCleanupAggregatesNotificationAndReleaseFailures(bool submissionPossible)
    {
        var owner = new SubmissionResourceRetirement(2);
        var notificationFailure = new IOException("notification failed");
        var releaseFailure = new InvalidDataException("resource release failed once");
        var participant = new SubmissionTestParticipant(_ => throw notificationFailure);
        var healthyParticipant = new SubmissionTestParticipant();
        var retrying = new SubmissionRetirementTestResource(attempt =>
        {
            if (attempt == 1)
            {
                throw releaseFailure;
            }
        });
        var independent = new SubmissionRetirementTestResource();
        owner.BeginRecording();
        owner.Retain(retrying, "retry release");
        owner.Retain(independent, "independent release");
        owner.Enlist(participant);
        owner.Enlist(healthyParticipant);
        if (submissionPossible)
        {
            owner.MarkSubmissionPossible();
        }

        var expected = submissionPossible
            ? SubmissionOutcome.SubmissionUncertain
            : SubmissionOutcome.DefinitelyAbandoned;
        var failure = Assert.Throws<AggregateException>(owner.ReleaseAllAfterRetirement);
        Assert.Contains(notificationFailure, failure.Flatten().InnerExceptions);
        Assert.Contains(releaseFailure, failure.Flatten().InnerExceptions);
        Assert.Equal(2, failure.Flatten().InnerExceptions.Count);
        Assert.Equal([expected], participant.Outcomes);
        Assert.Equal([expected], healthyParticipant.Outcomes);
        Assert.False(owner.HasRecording);
        Assert.Equal(1, retrying.Attempts);
        Assert.Equal(1, independent.SuccessfulReleases);
        Assert.Equal(2, owner.PendingResourceCount);
        owner.ReleaseAllAfterRetirement();
        Assert.Equal(2, retrying.Attempts);
        Assert.Equal(1, retrying.SuccessfulReleases);
        Assert.Equal(1, independent.Attempts);
        Assert.False(owner.HasPending);
        Assert.Equal([expected], participant.Outcomes);
        Assert.Equal([expected], healthyParticipant.Outcomes);
    }

    /// <summary>
    ///     Participant-only recordings still receive terminal outcomes and do not consume resource capacity or block
    ///     later frames.
    /// </summary>
    /// <param name="submissionPossible">Whether the empty resource recording crossed the native submission boundary.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TerminalCleanupResolvesParticipantsWithoutResources(bool submissionPossible)
    {
        var owner = new SubmissionResourceRetirement(1);
        var participant = new SubmissionTestParticipant();
        owner.BeginRecording();
        owner.Enlist(participant);
        if (submissionPossible)
        {
            owner.MarkSubmissionPossible();
        }

        owner.ReleaseAllAfterRetirement();
        var expected = submissionPossible
            ? SubmissionOutcome.SubmissionUncertain
            : SubmissionOutcome.DefinitelyAbandoned;
        Assert.Equal([expected], participant.Outcomes);
        Assert.False(owner.HasRecording);
        Assert.False(owner.HasPending);
        Assert.Equal(0, owner.PendingResourceCount);
        owner.ReleaseAllAfterRetirement();
        owner.BeginRecording();
        owner.AbandonRecording();
        Assert.Equal([expected], participant.Outcomes);
    }

    /// <summary>Even a frame without participants requires its execution result before new recording or fence association.</summary>
    [Fact]
    public void EmptySubmissionStillRequiresAnOutcomeReport()
    {
        var owner = new SubmissionResourceRetirement(1);
        owner.BeginRecording();
        owner.MarkSubmissionPossible();
        Assert.Throws<InvalidOperationException>(owner.BeginRecording);
        Assert.Throws<InvalidOperationException>(() => owner.AssociateUnfenced(1));
        owner.ReportSubmission(SubmissionOutcome.Submitted);
        owner.AssociateUnfenced(1);
        owner.BeginRecording();
        owner.AbandonRecording();
        Assert.False(owner.HasPending);
    }

    /// <summary>
    ///     Foreign threads cannot enlist participants or deliver outcomes, even when the corresponding owner-thread
    ///     operation is valid.
    /// </summary>
    [Fact]
    public void ForeignThreadCannotEnlistOrReportSubmission()
    {
        var owner = new SubmissionResourceRetirement(1);
        var accepted = new SubmissionTestParticipant();
        var rejected = new SubmissionTestParticipant();
        owner.BeginRecording();
        owner.Enlist(accepted);
        Exception? enlistError = null;
        var enlistWorker = new Thread(() => enlistError = Record.Exception(() => owner.Enlist(rejected)))
            { IsBackground = true };
        enlistWorker.Start();
        Assert.True(enlistWorker.Join(TimeSpan.FromSeconds(10)),
            "The bounded foreign-thread enlistment check did not finish.");
        Assert.IsType<InvalidOperationException>(enlistError);
        Assert.True(owner.HasRecording);
        owner.MarkSubmissionPossible();
        Exception? reportError = null;
        var reportWorker =
            new Thread(() => reportError = Record.Exception(() => owner.ReportSubmission(SubmissionOutcome.Submitted)))
                { IsBackground = true };
        reportWorker.Start();
        Assert.True(reportWorker.Join(TimeSpan.FromSeconds(10)),
            "The bounded foreign-thread outcome check did not finish.");
        Assert.IsType<InvalidOperationException>(reportError);
        Assert.Empty(accepted.Outcomes);
        Assert.Empty(rejected.Outcomes);
        owner.ReportSubmission(SubmissionOutcome.Submitted);
        Assert.Equal([SubmissionOutcome.Submitted], accepted.Outcomes);
        Assert.Empty(rejected.Outcomes);
    }
}
