namespace Slfx77.Multitool.Core.Lifetime;

/// <summary>Bounds resource ownership across recording, possible submission and caller-proven retirement.</summary>
/// <remarks>
///     This creating-thread owner contains no device, queue, timer or implicit completion policy.
///     Mark possible submission before executing native work; associate a fence only after its actual
///     queue signal succeeds. Completion is never inferred from submission, presentation or frame counts.
///     Unknown submissions stay owned until explicitly covered by a later signal or complete retirement.
///     Empty recordings allocate no batches. Dependency stages apply within each recording's batch;
///     different batches are independent. Disposers must support retry after partial failure.
///     Submission participants receive one outcome per recording, independently of resource retirement.
/// </remarks>
public sealed class SubmissionResourceRetirement
{
    private readonly List<SubmissionResourceBatch> _batches = [];
    private readonly int _maximumPendingResources;
    private readonly int _maximumSubmissionParticipants;
    private readonly int _threadId = Environment.CurrentManagedThreadId;
    private ulong _lastAssociatedFence;
    private bool _notifying;
    private HashSet<ISubmissionParticipant>? _participantIdentities;
    private List<ISubmissionParticipant>? _participants;
    private int _pendingResourceCount;
    private bool _pendingSubmissionOutcome;
    private bool _recording;
    private SubmissionResourceBatch? _recordingBatch;
    private bool _releasing;

    /// <summary>Creates a bounded resource owner on the current managed thread.</summary>
    /// <param name="maximumPendingResources">
    ///     Positive maximum number of retained registrations, including failed release
    ///     batches.
    /// </param>
    /// <param name="maximumSubmissionParticipants">Positive maximum number of distinct participants in one recording.</param>
    /// <exception cref="ArgumentOutOfRangeException">Either maximum is not positive.</exception>
    public SubmissionResourceRetirement(int maximumPendingResources, int maximumSubmissionParticipants = 4096)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumPendingResources);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumSubmissionParticipants);
        _maximumPendingResources = maximumPendingResources;
        _maximumSubmissionParticipants = maximumSubmissionParticipants;
    }

    /// <summary>Gets whether any resource registrations remain owned, including uncertain or failed batches.</summary>
    /// <exception cref="InvalidOperationException">Access is outside the creating thread.</exception>
    public bool HasPending
    {
        get
        {
            VerifyAccess();
            return _pendingResourceCount != 0;
        }
    }

    /// <summary>Gets the retained registration count; partial release does not reduce a batch's count.</summary>
    /// <exception cref="InvalidOperationException">Access is outside the creating thread.</exception>
    public int PendingResourceCount
    {
        get
        {
            VerifyAccess();
            return _pendingResourceCount;
        }
    }

    /// <summary>Gets whether a recording is active, including an empty recording with no allocated batch.</summary>
    /// <exception cref="InvalidOperationException">Access is outside the creating thread.</exception>
    public bool HasRecording
    {
        get
        {
            VerifyAccess();
            return _recording;
        }
    }

    /// <summary>Begins one recording without allocating a resource batch.</summary>
    /// <exception cref="InvalidOperationException">
    ///     A recording is active, a submission outcome remains unresolved, callbacks
    ///     are executing, or access is on another thread.
    /// </exception>
    public void BeginRecording()
    {
        VerifyMutation();
        if (_recording)
        {
            throw new InvalidOperationException("A resource recording is already active.");
        }

        if (_pendingSubmissionOutcome)
        {
            throw new InvalidOperationException(
                "The previous submission outcome must be reported before another recording begins.");
        }

        _recording = true;
    }

    /// <summary>Enlists a participant once by reference identity in the current recording's submission outcome.</summary>
    /// <param name="participant">Participant to notify after this recording closes; no resource ownership transfers.</param>
    /// <exception cref="ArgumentNullException">The participant is null.</exception>
    /// <exception cref="InvalidOperationException">
    ///     No recording is active, participant capacity is exhausted, callbacks are
    ///     executing, or access is on another thread.
    /// </exception>
    /// <remarks>
    ///     Repeated enlistment of the same object is a no-op, including at capacity. Equality overrides
    ///     are never invoked. Rejected participants receive no notification. Participants may be enlisted again
    ///     in a later recording after this recording's outcome has been reported.
    /// </remarks>
    public void Enlist(ISubmissionParticipant participant)
    {
        VerifyMutation();
        ArgumentNullException.ThrowIfNull(participant);
        RequireRecording();
        if (_participantIdentities?.Contains(participant) == true)
        {
            return;
        }

        if ((_participants?.Count ?? 0) >= _maximumSubmissionParticipants)
        {
            throw new InvalidOperationException("The submission participant registration limit has been reached.");
        }

        _participants ??= [];
        _participantIdentities ??= new HashSet<ISubmissionParticipant>(ReferenceEqualityComparer.Instance);
        var count = checked(_participants.Count + 1);
        _participants.EnsureCapacity(count);
        _participantIdentities.EnsureCapacity(count);
        _participantIdentities.Add(participant);
        _participants.Add(participant);
    }

    /// <summary>Transfers one resource to the active recording after validating arguments and bounded capacity.</summary>
    /// <param name="resource">Resource to retain until the recording's execution is safely retired.</param>
    /// <param name="label">Diagnostic ownership label.</param>
    /// <param name="stage">Nonnegative dependency stage; earlier stages must release before later stages in this batch.</param>
    /// <exception cref="ArgumentNullException">The resource or label is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The stage is negative.</exception>
    /// <exception cref="InvalidOperationException">
    ///     No recording is active, capacity is exhausted, callbacks are executing, or
    ///     access is on another thread.
    /// </exception>
    /// <remarks>
    ///     Ownership transfers only on success. Rejected resources remain the caller's responsibility.
    ///     Each registration consumes capacity independently; callers must not transfer the same ownership
    ///     twice. A whole application staging bundle may be transferred as one disposable resource.
    /// </remarks>
    public void Retain(IDisposable resource, string label, int stage = 0)
    {
        VerifyMutation();
        ArgumentNullException.ThrowIfNull(resource);
        ArgumentNullException.ThrowIfNull(label);
        ArgumentOutOfRangeException.ThrowIfNegative(stage);
        if (!_recording)
        {
            throw new InvalidOperationException("Resource retention requires an active recording.");
        }

        if (_pendingResourceCount >= _maximumPendingResources)
        {
            throw new InvalidOperationException("The pending resource registration limit has been reached.");
        }

        if (_recordingBatch is null)
        {
            var batch = new SubmissionResourceBatch();
            _batches.EnsureCapacity(checked(_batches.Count + 1));
            batch.Retain(resource, label, stage);
            _batches.Add(batch);
            _recordingBatch = batch;
        }
        else
        {
            _recordingBatch.Retain(resource, label, stage);
        }

        _pendingResourceCount++;
    }

    /// <summary>Closes the recording as possibly submitted before the caller executes its native submission.</summary>
    /// <exception cref="InvalidOperationException">
    ///     No recording is active, callbacks are executing, or access is on another
    ///     thread.
    /// </exception>
    /// <remarks>
    ///     This classification performs no releases and establishes no completion. A failing or
    ///     ambiguous native execute call leaves the batch unfenced and owned. The caller must subsequently
    ///     report Submitted or SubmissionUncertain before starting another recording or associating a fence.
    /// </remarks>
    public void MarkSubmissionPossible()
    {
        VerifyMutation();
        RequireRecording();
        if (_recordingBatch is not null)
        {
            _recordingBatch.State = SubmissionResourceState.Unfenced;
        }

        _recordingBatch = null;
        _recording = false;
        _pendingSubmissionOutcome = true;
    }

    /// <summary>Resolves a possible submission and notifies every enlisted participant once.</summary>
    /// <param name="outcome">
    ///     Submitted after execution is accepted, or SubmissionUncertain when acceptance cannot be
    ///     established.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException">The outcome is neither Submitted nor SubmissionUncertain.</exception>
    /// <exception cref="InvalidOperationException">
    ///     No submission outcome is pending, callbacks are executing, or access is on
    ///     another thread.
    /// </exception>
    /// <exception cref="AggregateException">One or more participants failed; every participant was attempted and detached.</exception>
    /// <remarks>
    ///     Accepted submission establishes ordering, not GPU completion. Retained resources remain
    ///     unfenced until an actual successful signal or explicit retirement proof covers them. An error in a
    ///     participant does not undo the reported outcome and must not cause the notification to be retried.
    /// </remarks>
    public void ReportSubmission(SubmissionOutcome outcome)
    {
        VerifyMutation();
        if (outcome is not (SubmissionOutcome.Submitted or SubmissionOutcome.SubmissionUncertain))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome),
                "A possible submission must be reported as submitted or uncertain.");
        }

        if (!_pendingSubmissionOutcome)
        {
            throw new InvalidOperationException("No submission outcome is pending.");
        }

        _pendingSubmissionOutcome = false;
        NotifyParticipants(outcome);
    }

    /// <summary>Associates every currently unfenced batch with a successful queue signal that covers those submissions.</summary>
    /// <param name="fence">
    ///     Actual signaled completion value, positive and strictly greater than every previously associated
    ///     value.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     The fence is zero, the device-removal sentinel, or not strictly
    ///     increasing.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    ///     A submission outcome remains unresolved, callbacks are executing, or access
    ///     is on another thread.
    /// </exception>
    /// <remarks>
    ///     The caller must prove the signal follows all covered submissions on the relevant queue.
    ///     Active recordings are excluded. Empty submissions may still associate a signal; no batch is allocated.
    /// </remarks>
    public void AssociateUnfenced(ulong fence)
    {
        VerifyMutation();
        if (_pendingSubmissionOutcome)
        {
            throw new InvalidOperationException(
                "The submission outcome must be reported before associating a queue signal.");
        }

        if (fence == 0 || fence == ulong.MaxValue || fence <= _lastAssociatedFence)
        {
            throw new ArgumentOutOfRangeException(nameof(fence),
                "A queue signal must be positive, strictly increasing and distinct from the device-removal sentinel.");
        }

        foreach (var batch in _batches)
        {
            if (batch.State != SubmissionResourceState.Unfenced)
            {
                continue;
            }

            batch.Fence = fence;
            batch.State = SubmissionResourceState.Fenced;
        }

        _lastAssociatedFence = fence;
    }

    /// <summary>Classifies the active recording as definitely unsubmitted and ready for a later release pass.</summary>
    /// <exception cref="InvalidOperationException">
    ///     No recording is active, callbacks are executing, or access is on another
    ///     thread.
    /// </exception>
    /// <exception cref="AggregateException">
    ///     One or more participants failed; abandonment still completed and every participant
    ///     was attempted and detached.
    /// </exception>
    /// <remarks>
    ///     The caller must not abandon a recording after submission becomes possible. This method
    ///     notifies participants of definite abandonment but invokes no disposer; ReleaseCompleted can
    ///     subsequently drain its ready resources even with a zero completion value.
    /// </remarks>
    public void AbandonRecording()
    {
        VerifyMutation();
        RequireRecording();
        if (_recordingBatch is not null)
        {
            _recordingBatch.State = SubmissionResourceState.Ready;
        }

        _recordingBatch = null;
        _recording = false;
        NotifyParticipants(SubmissionOutcome.DefinitelyAbandoned);
    }

    /// <summary>Releases ready batches and batches covered by the caller's observed completion value.</summary>
    /// <param name="completed">Actual completed queue value; zero is valid and never implies unknown submission completion.</param>
    /// <exception cref="ArgumentOutOfRangeException">The value is the device-removal sentinel rather than a completion proof.</exception>
    /// <exception cref="InvalidOperationException">Callbacks are executing or access is on another thread.</exception>
    /// <exception cref="AggregateException">One or more independent batch releases failed and remain owned for retry.</exception>
    /// <remarks>
    ///     Active recordings and unfenced submissions remain owned regardless of the numeric
    ///     completion value. Independent ready batches are attempted even when another batch fails.
    /// </remarks>
    public void ReleaseCompleted(ulong completed)
    {
        VerifyMutation();
        if (completed == ulong.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(completed), "Device removal is not a queue completion value.");
        }

        foreach (var batch in _batches)
        {
            if (batch.State == SubmissionResourceState.Fenced && batch.Fence <= completed)
            {
                batch.State = SubmissionResourceState.Ready;
            }
        }

        ReleaseReady();
    }

    /// <summary>Releases all retained batches after the caller explicitly proves complete idle or terminal-device retirement.</summary>
    /// <exception cref="InvalidOperationException">Callbacks are executing or access is on another thread.</exception>
    /// <exception cref="AggregateException">
    ///     Participant notifications or resource releases failed; failed releases remain
    ///     owned for retry.
    /// </exception>
    /// <remarks>
    ///     This method establishes no proof itself. The caller must first prove no retained
    ///     resource can still be referenced by execution. It includes active recordings and unknown
    ///     submissions, closes the recording, and retains failed releases for subsequent explicit retries.
    ///     An active recording is definitely abandoned; an unresolved possible submission is uncertain.
    ///     Participants are detached after one notification, even on failure, and cannot prevent releases.
    /// </remarks>
    public void ReleaseAllAfterRetirement()
    {
        VerifyMutation();
        SubmissionOutcome? outcome = _recording
            ? SubmissionOutcome.DefinitelyAbandoned
            : _pendingSubmissionOutcome
                ? SubmissionOutcome.SubmissionUncertain
                : null;
        _recordingBatch = null;
        _recording = false;
        _pendingSubmissionOutcome = false;
        foreach (var batch in _batches)
        {
            batch.State = SubmissionResourceState.Ready;
        }

        List<Exception>? failures = null;
        if (outcome is { } resolved)
        {
            try
            {
                NotifyParticipants(resolved);
            }
            catch (Exception failure)
            {
                (failures ??= []).Add(failure);
            }
        }

        try
        {
            ReleaseReady();
        }
        catch (Exception failure)
        {
            (failures ??= []).Add(failure);
        }

        if (failures is not null)
        {
            throw new AggregateException("Submission retirement callbacks failed.", failures);
        }
    }

    /// <summary>Detaches participants before attempting every outcome callback under a mutation guard.</summary>
    /// <param name="outcome">Final classification for the closed recording.</param>
    /// <exception cref="AggregateException">One or more independent callbacks failed; none remain enlisted.</exception>
    private void NotifyParticipants(SubmissionOutcome outcome)
    {
        var participants = _participants;
        var identities = _participantIdentities;
        _participants = null;
        _participantIdentities = null;
        if (participants is null)
        {
            return;
        }

        List<Exception>? failures = null;
        _notifying = true;
        try
        {
            foreach (var participant in participants)
            {
                try
                {
                    participant.OnSubmissionOutcome(outcome);
                }
                catch (Exception failure)
                {
                    (failures ??= []).Add(failure);
                }
            }
        }
        finally
        {
            participants.Clear();
            identities?.Clear();
            _participants = participants;
            _participantIdentities = identities;
            _notifying = false;
        }

        if (failures is not null)
        {
            throw new AggregateException("Submission outcome callbacks failed.", failures);
        }
    }

    /// <summary>Attempts each ready batch once and removes only fully released batches from capacity accounting.</summary>
    /// <exception cref="AggregateException">Release failures remain retained in their original batch owners.</exception>
    private void ReleaseReady()
    {
        List<Exception>? failures = null;
        _releasing = true;
        try
        {
            var retained = 0;
            var count = _batches.Count;
            for (var index = 0; index < count; index++)
            {
                var batch = _batches[index];
                if (batch.State == SubmissionResourceState.Ready)
                {
                    try
                    {
                        batch.Resources.Dispose();
                    }
                    catch (Exception failure)
                    {
                        (failures ??= []).Add(failure);
                    }
                }

                if (batch.State != SubmissionResourceState.Ready || batch.Resources.HasPending)
                {
                    _batches[retained++] = batch;
                }
                else
                {
                    _pendingResourceCount -= batch.RegistrationCount;
                }
            }

            _batches.RemoveRange(retained, count - retained);
        }
        finally
        {
            _releasing = false;
        }

        if (failures is not null)
        {
            throw new AggregateException("Submission resource releases remain pending.", failures);
        }
    }

    /// <summary>Rejects ownership transitions without a current recording.</summary>
    /// <exception cref="InvalidOperationException">No recording is active.</exception>
    private void RequireRecording()
    {
        if (!_recording)
        {
            throw new InvalidOperationException("No resource recording is active.");
        }
    }

    /// <summary>Rejects cross-thread access and every mutation attempted from a release or outcome callback.</summary>
    /// <exception cref="InvalidOperationException">The thread does not match or a callback pass is executing.</exception>
    private void VerifyMutation()
    {
        VerifyAccess();
        if (_releasing || _notifying)
        {
            throw new InvalidOperationException(
                "Submission ownership cannot change during release or outcome callbacks.");
        }
    }

    /// <summary>Enforces the creating thread without requiring native platform services.</summary>
    /// <exception cref="InvalidOperationException">Access is outside the creating managed thread.</exception>
    private void VerifyAccess()
    {
        if (Environment.CurrentManagedThreadId != _threadId)
        {
            throw new InvalidOperationException("Submission resource retirement is restricted to its creating thread.");
        }
    }
}
