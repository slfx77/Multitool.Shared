namespace Slfx77.Multitool.Core.Lifetime;

/// <summary>Bounds resource ownership across recording, possible submission and caller-proven retirement.</summary>
/// <remarks>This creating-thread owner contains no device, queue, timer or implicit completion policy.
/// Mark possible submission before executing native work; associate a fence only after its actual
/// queue signal succeeds. Completion is never inferred from submission, presentation or frame counts.
/// Unknown submissions stay owned until explicitly covered by a later signal or complete retirement.
/// Empty recordings allocate no batches. Dependency stages apply within each recording's batch;
/// different batches are independent. Disposers must support retry after partial failure.</remarks>
public sealed class SubmissionResourceRetirement
{
    private readonly int _threadId = Environment.CurrentManagedThreadId;
    private readonly int _maximumPendingResources;
    private readonly List<SubmissionResourceBatch> _batches = [];
    private SubmissionResourceBatch? _recordingBatch;
    private int _pendingResourceCount;
    private ulong _lastAssociatedFence;
    private bool _recording;
    private bool _releasing;

    /// <summary>Creates a bounded resource owner on the current managed thread.</summary>
    /// <param name="maximumPendingResources">Positive maximum number of retained registrations, including failed release batches.</param>
    /// <exception cref="ArgumentOutOfRangeException">The maximum is not positive.</exception>
    public SubmissionResourceRetirement(int maximumPendingResources)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumPendingResources);
        _maximumPendingResources = maximumPendingResources;
    }

    /// <summary>Gets whether any resource registrations remain owned, including uncertain or failed batches.</summary>
    /// <exception cref="InvalidOperationException">Access is outside the creating thread.</exception>
    public bool HasPending { get { VerifyAccess(); return _pendingResourceCount != 0; } }

    /// <summary>Gets the retained registration count; partial release does not reduce a batch's count.</summary>
    /// <exception cref="InvalidOperationException">Access is outside the creating thread.</exception>
    public int PendingResourceCount { get { VerifyAccess(); return _pendingResourceCount; } }

    /// <summary>Gets whether a recording is active, including an empty recording with no allocated batch.</summary>
    /// <exception cref="InvalidOperationException">Access is outside the creating thread.</exception>
    public bool HasRecording { get { VerifyAccess(); return _recording; } }

    /// <summary>Begins one recording without allocating a resource batch.</summary>
    /// <exception cref="InvalidOperationException">A recording is already active, release callbacks are executing, or access is on another thread.</exception>
    public void BeginRecording()
    {
        VerifyMutation();
        if (_recording) throw new InvalidOperationException("A resource recording is already active.");
        _recording = true;
    }

    /// <summary>Transfers one resource to the active recording after validating arguments and bounded capacity.</summary>
    /// <param name="resource">Resource to retain until the recording's execution is safely retired.</param>
    /// <param name="label">Diagnostic ownership label.</param>
    /// <param name="stage">Nonnegative dependency stage; earlier stages must release before later stages in this batch.</param>
    /// <exception cref="ArgumentNullException">The resource or label is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The stage is negative.</exception>
    /// <exception cref="InvalidOperationException">No recording is active, capacity is exhausted, release callbacks are executing, or access is on another thread.</exception>
    /// <remarks>Ownership transfers only on success. Rejected resources remain the caller's responsibility.
    /// Each registration consumes capacity independently; callers must not transfer the same ownership
    /// twice. A whole application staging bundle may be transferred as one disposable resource.</remarks>
    public void Retain(IDisposable resource, string label, int stage = 0)
    {
        VerifyMutation();
        ArgumentNullException.ThrowIfNull(resource);
        ArgumentNullException.ThrowIfNull(label);
        ArgumentOutOfRangeException.ThrowIfNegative(stage);
        if (!_recording) throw new InvalidOperationException("Resource retention requires an active recording.");
        if (_pendingResourceCount >= _maximumPendingResources)
            throw new InvalidOperationException("The pending resource registration limit has been reached.");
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
    /// <exception cref="InvalidOperationException">No recording is active, release callbacks are executing, or access is on another thread.</exception>
    /// <remarks>This classification performs no releases and establishes no completion. A failing or
    /// ambiguous native execute call leaves the batch unfenced and owned.</remarks>
    public void MarkSubmissionPossible()
    {
        VerifyMutation();
        RequireRecording();
        if (_recordingBatch is not null) _recordingBatch.State = SubmissionResourceState.Unfenced;
        _recordingBatch = null;
        _recording = false;
    }

    /// <summary>Associates every currently unfenced batch with a successful queue signal that covers those submissions.</summary>
    /// <param name="fence">Actual signaled completion value, positive and strictly greater than every previously associated value.</param>
    /// <exception cref="ArgumentOutOfRangeException">The fence is zero, the device-removal sentinel, or not strictly increasing.</exception>
    /// <exception cref="InvalidOperationException">Release callbacks are executing or access is on another thread.</exception>
    /// <remarks>The caller must prove the signal follows all covered submissions on the relevant queue.
    /// Active recordings are excluded. Empty submissions may still associate a signal; no batch is allocated.</remarks>
    public void AssociateUnfenced(ulong fence)
    {
        VerifyMutation();
        if (fence == 0 || fence == ulong.MaxValue || fence <= _lastAssociatedFence)
            throw new ArgumentOutOfRangeException(nameof(fence), "A queue signal must be positive, strictly increasing and distinct from the device-removal sentinel.");
        foreach (var batch in _batches)
        {
            if (batch.State != SubmissionResourceState.Unfenced) continue;
            batch.Fence = fence;
            batch.State = SubmissionResourceState.Fenced;
        }
        _lastAssociatedFence = fence;
    }

    /// <summary>Classifies the active recording as definitely unsubmitted and ready for a later release pass.</summary>
    /// <exception cref="InvalidOperationException">No recording is active, release callbacks are executing, or access is on another thread.</exception>
    /// <remarks>The caller must not abandon a recording after submission becomes possible. This method
    /// invokes no disposer; ReleaseCompleted can subsequently drain its ready resources even with a zero completion value.</remarks>
    public void AbandonRecording()
    {
        VerifyMutation();
        RequireRecording();
        if (_recordingBatch is not null) _recordingBatch.State = SubmissionResourceState.Ready;
        _recordingBatch = null;
        _recording = false;
    }

    /// <summary>Releases ready batches and batches covered by the caller's observed completion value.</summary>
    /// <param name="completed">Actual completed queue value; zero is valid and never implies unknown submission completion.</param>
    /// <exception cref="ArgumentOutOfRangeException">The value is the device-removal sentinel rather than a completion proof.</exception>
    /// <exception cref="InvalidOperationException">Release callbacks are executing or access is on another thread.</exception>
    /// <exception cref="AggregateException">One or more independent batch releases failed and remain owned for retry.</exception>
    /// <remarks>Active recordings and unfenced submissions remain owned regardless of the numeric
    /// completion value. Independent ready batches are attempted even when another batch fails.</remarks>
    public void ReleaseCompleted(ulong completed)
    {
        VerifyMutation();
        if (completed == ulong.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(completed), "Device removal is not a queue completion value.");
        foreach (var batch in _batches)
            if (batch.State == SubmissionResourceState.Fenced && batch.Fence <= completed)
                batch.State = SubmissionResourceState.Ready;
        ReleaseReady();
    }

    /// <summary>Releases all retained batches after the caller explicitly proves complete idle or terminal-device retirement.</summary>
    /// <exception cref="InvalidOperationException">Release callbacks are executing or access is on another thread.</exception>
    /// <exception cref="AggregateException">One or more independent batch releases failed and remain owned for retry.</exception>
    /// <remarks>This method establishes no proof itself. The caller must first prove no retained
    /// resource can still be referenced by execution. It includes active recordings and unknown
    /// submissions, closes the recording, and retains failed releases for subsequent explicit retries.</remarks>
    public void ReleaseAllAfterRetirement()
    {
        VerifyMutation();
        _recordingBatch = null;
        _recording = false;
        foreach (var batch in _batches) batch.State = SubmissionResourceState.Ready;
        ReleaseReady();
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
                    try { batch.Resources.Dispose(); }
                    catch (Exception failure) { (failures ??= []).Add(failure); }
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
            throw new AggregateException("Submission resource releases remain pending.", failures);
    }

    /// <summary>Rejects ownership transitions without a current recording.</summary>
    /// <exception cref="InvalidOperationException">No recording is active.</exception>
    private void RequireRecording()
    {
        if (!_recording) throw new InvalidOperationException("No resource recording is active.");
    }

    /// <summary>Rejects cross-thread access and every mutation attempted from a resource release callback.</summary>
    /// <exception cref="InvalidOperationException">The thread does not match or a release pass is executing.</exception>
    private void VerifyMutation()
    {
        VerifyAccess();
        if (_releasing) throw new InvalidOperationException("Submission resource ownership cannot change during release callbacks.");
    }

    /// <summary>Enforces the creating thread without requiring native platform services.</summary>
    /// <exception cref="InvalidOperationException">Access is outside the creating managed thread.</exception>
    private void VerifyAccess()
    {
        if (Environment.CurrentManagedThreadId != _threadId)
            throw new InvalidOperationException("Submission resource retirement is restricted to its creating thread.");
    }
}
