using System.Diagnostics.CodeAnalysis;

namespace Slfx77.Multitool.Core.Lifetime;

/// <summary>Releases already-retired resources independently and retains failed release actions for retry.</summary>
/// <remarks>
///     This owner-thread collection establishes no execution safety. Its caller must first retire all
///     users of these resources. Actions added during a release remain owned for a later call. Reentrant
///     disposal never executes the same action twice. Actions must support retry after partial failure.
///     Lower-numbered stages release dependents first; a failed stage retains every later prerequisite.
///     This collection does not own a thread, timer, GPU fence, or automatic retry loop. The caller
///     retains it and retries <see cref="Dispose" /> until <see cref="HasPending" /> becomes false.
///     Callbacks and the reporter run synchronously on the caller's thread; their duration is unbounded
///     by this collection. Separate calls may add new retired resources after an earlier successful drain.
/// </remarks>
public sealed class RetiredResourceDisposal : IDisposable
{
    // Entries hold either an IDisposable or an Action, avoiding a delegate allocation for each resource.
    private readonly List<(object Release, string Label, int Stage)> _pending = [];
    private readonly Action<string, Exception>? _report;
    private int _currentStage;
    private int _earliestAddedStage = int.MaxValue;
    private bool _releasing;

    /// <summary>Creates a retired-resource collection with an optional contained reporter.</summary>
    /// <param name="report">Diagnostic sink whose failure cannot interrupt independent releases.</param>
    public RetiredResourceDisposal(Action<string, Exception>? report = null)
    {
        _report = report;
    }

    /// <summary>Gets whether releases are queued or a drain is currently executing callbacks.</summary>
    public bool HasPending => _pending.Count != 0 || _releasing;

    /// <summary>Attempts independent siblings once; failures retain that action and every later prerequisite stage.</summary>
    /// <remarks>
    ///     The current queue is snapshotted and sorted by stage; equal stages retain insertion order.
    ///     Each admitted snapshot action is attempted at most once in this pass. A recursive call
    ///     returns immediately; newly transferred actions wait for a later outer call. Successful
    ///     actions are removed, while failures and blocked prerequisites remain reachable for retry.
    ///     Reporter failures are contained and do not replace the actual release failures.
    /// </remarks>
    /// <exception cref="AggregateException">
    ///     At least one attempted action failed; its ownership and blocked prerequisites
    ///     remain pending.
    /// </exception>
    [SuppressMessage("Design", "RCS1075:Avoid empty catch clause that catches System.Exception",
        Justification = "Reporter failures must not replace release failures or prevent independent resources from retiring.")]
    public void Dispose()
    {
        if (_releasing || _pending.Count == 0)
        {
            return;
        }

        // Snapshot allocation may fail; keep the original owner retryable until that succeeds.
        var releases = Snapshot();
        _releasing = true;
        _earliestAddedStage = int.MaxValue;
        _pending.Clear();
        List<Exception>? failures = null;
        int? failedStage = null;
        try
        {
            foreach (var item in releases)
            {
                if ((failedStage is int blockedAfter && blockedAfter < item.Stage) || _earliestAddedStage < item.Stage)
                {
                    _pending.Add(item);
                    continue;
                }

                _currentStage = item.Stage;
                try
                {
                    if (item.Release is IDisposable resource)
                    {
                        resource.Dispose();
                    }
                    else
                    {
                        ((Action)item.Release)();
                    }
                }
                catch (Exception exception)
                {
                    _pending.Add(item);
                    failedStage ??= item.Stage;
                    (failures ??= []).Add(exception);
                    try
                    {
                        _report?.Invoke(item.Label, exception);
                    }
                    catch (Exception)
                    {
                        /* A reporter must not skip an independent native release. */
                    }
                }
            }
        }
        finally
        {
            _releasing = false;
            _currentStage = 0;
        }

        if (failures is not null)
        {
            throw new AggregateException("Retired resource releases remain pending.", failures);
        }
    }

    /// <summary>Transfers one already-retired disposable resource into the collection.</summary>
    /// <param name="resource">Owned resource, or null for an absent optional allocation.</param>
    /// <param name="label">Diagnostic ownership label.</param>
    /// <param name="stage">Nonnegative dependency stage; all earlier stages must succeed first.</param>
    /// <remarks>
    ///     Null resources are ignored after validating the stage. A nonnull resource is retained by
    ///     this collection until disposal succeeds; a failed disposal must be safe to retry.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="stage" /> is negative.</exception>
    /// <exception cref="ArgumentNullException">A nonnull resource has a null <paramref name="label" />.</exception>
    /// <exception cref="InvalidOperationException">A callback tries to add a stage earlier than the stage already executing.</exception>
    public void Add(IDisposable? resource, string label, int stage = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(stage);
        if (resource is not null)
        {
            ArgumentNullException.ThrowIfNull(label);
            AddCore(resource, label, stage);
        }
    }

    /// <summary>Transfers one already-retired release action into the collection.</summary>
    /// <param name="release">Release action retaining its own captured resource identity.</param>
    /// <param name="label">Diagnostic ownership label.</param>
    /// <param name="stage">Nonnegative dependency stage; equal-stage siblings are independent.</param>
    /// <remarks>
    ///     Validated actions transfer into this owner without executing. During disposal, a newly
    ///     added action is deferred to a later call and blocks later prerequisite stages in this pass.
    ///     Rejected actions remain the caller's responsibility. Duplicate actions are separate transfers.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="release" /> or <paramref name="label" /> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="stage" /> is negative.</exception>
    /// <exception cref="InvalidOperationException">A callback tries to add a stage earlier than the stage already executing.</exception>
    public void Add(Action release, string label, int stage = 0)
    {
        ArgumentNullException.ThrowIfNull(release);
        ArgumentNullException.ThrowIfNull(label);
        ArgumentOutOfRangeException.ThrowIfNegative(stage);
        AddCore(release, label, stage);
    }

    private void AddCore(object release, string label, int stage)
    {
        if (_releasing && stage < _currentStage)
        {
            throw new InvalidOperationException(
                "A prerequisite stage has already begun; an earlier dependent cannot be transferred now.");
        }

        _pending.Add((release, label, stage));
        if (_releasing)
        {
            _earliestAddedStage = Math.Min(_earliestAddedStage, stage);
        }
    }

    private (object Release, string Label, int Stage)[] Snapshot()
    {
        // Frame pin batches normally share one stage. Preserve their order without sorting or sort scratch arrays.
        for (var index = 1; index < _pending.Count; index++)
        {
            if (_pending[index - 1].Stage > _pending[index].Stage)
            {
                return _pending.OrderBy(static item => item.Stage).ToArray();
            }
        }

        return _pending.ToArray();
    }
}
