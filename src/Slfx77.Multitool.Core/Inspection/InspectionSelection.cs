namespace Slfx77.Multitool.Core.Inspection;

/// <summary>Applies fresh ordered hits with source-bound selection, cycling and bounded back history.</summary>
/// <remarks>
///     Callers serialize reads and mutations. Concurrent/reentrant mutators are rejected before
///     changing state, including calls made by result-list accessors. No events, background work or source
///     ownership are created. Hosts invalidate queries when camera/sample/visibility changes and unbind
///     when the source ends; target/history survive only changes within the same exact domain.
/// </remarks>
public sealed class InspectionSelection
{
    private readonly InspectionTarget?[] _history;
    private readonly int _maximumResults;
    private InspectionQuery? _activeQuery;
    private int _historyStart;
    private int _mutating;

    /// <summary>Allocates the caller-bounded history ring and retains the result materialization limit.</summary>
    /// <param name="historyCapacity">Maximum retained targets; zero disables back history.</param>
    /// <param name="maximumResults">Positive maximum result count admitted before materialization.</param>
    /// <exception cref="ArgumentOutOfRangeException">A bound is negative or the result limit is zero.</exception>
    public InspectionSelection(int historyCapacity, int maximumResults)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(historyCapacity);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumResults);
        _history = new InspectionTarget?[historyCapacity];
        _maximumResults = maximumResults;
    }

    /// <summary>Gets the exact bound source/catalog domain, or null when unbound.</summary>
    public InspectionDomain? Domain { get; private set; }

    /// <summary>Gets the selected target independently of changing camera/sample query context.</summary>
    public InspectionTarget? SelectedTarget { get; private set; }

    /// <summary>Gets current query evidence, or null after context invalidation or an explicit selection command.</summary>
    public InspectionResult? CurrentResult { get; private set; }

    /// <summary>Gets the number of retained prior target identities.</summary>
    public int HistoryCount { get; private set; }

    /// <summary>Binds a new domain and clears prior state; binding the same exact reference does nothing.</summary>
    /// <param name="domain">New stable mapping, or null to release all retained domain/target references.</param>
    /// <exception cref="InvalidOperationException">Another mutation is active.</exception>
    public void Bind(InspectionDomain? domain)
    {
        EnterMutation();
        try
        {
            if (ReferenceEquals(domain, Domain))
            {
                return;
            }

            ClearCore();
            Domain = domain;
        }
        finally
        {
            ExitMutation();
        }
    }

    /// <summary>Replaces pending query admission and clears old hit evidence without changing selection/history.</summary>
    /// <returns>A single-use token owned by this controller.</returns>
    /// <exception cref="InvalidOperationException">No domain is bound or another mutation is active.</exception>
    public InspectionQuery BeginQuery()
    {
        EnterMutation();
        try
        {
            var query = new InspectionQuery(Domain ??
                                            throw new InvalidOperationException("No inspection domain is bound."));
            _activeQuery = query;
            CurrentResult = null;
            return query;
        }
        finally
        {
            ExitMutation();
        }
    }

    /// <summary>Expires pending queries and geometric evidence while preserving the selected target and back history.</summary>
    /// <exception cref="InvalidOperationException">Another mutation is active.</exception>
    public void InvalidateQueries()
    {
        EnterMutation();
        try
        {
            InvalidateCore();
        }
        finally
        {
            ExitMutation();
        }
    }

    /// <summary>Atomically consumes a current ordered hit list and selects its next target after the current one.</summary>
    /// <param name="query">Exact token previously minted by this controller.</param>
    /// <param name="orderedResults">At most one result per target, in the provider's explicit ranking order.</param>
    /// <param name="missBehavior">Selection policy for an accepted empty list.</param>
    /// <param name="cancellationToken">Checked before reading a current list and before publication.</param>
    /// <returns>
    ///     True when the current query was accepted and consumed, including an empty list; false for a foreign, expired
    ///     or consumed token without accessing the list.
    /// </returns>
    /// <exception cref="ArgumentNullException">The query, or a current query's result list, is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Current results exceed the budget, contain nulls, duplicate targets or foreign
    ///     domains, or the miss policy is undefined.
    /// </exception>
    /// <exception cref="OperationCanceledException">A current query is canceled before publication.</exception>
    /// <exception cref="InvalidOperationException">Another mutation is active.</exception>
    /// <remarks>
    ///     Validation, list-access and cancellation failures retain the token for a corrected retry
    ///     and leave selection/history unchanged. The bounded list is copied before publication. Callbacks
    ///     in a custom list may catch a reentry rejection but cannot mutate this controller. Count is captured
    ///     once; this bounds the indexed reads, not coherence of concurrently changing provider data.
    ///     Providers must supply their own coherent result view when their underlying data can change.
    /// </remarks>
    public bool TryApply(InspectionQuery query, IReadOnlyList<InspectionResult> orderedResults,
        InspectionMissBehavior missBehavior, CancellationToken cancellationToken = default)
    {
        EnterMutation();
        try
        {
            ArgumentNullException.ThrowIfNull(query);
            if (!ReferenceEquals(query, _activeQuery))
            {
                return false;
            }

            cancellationToken.ThrowIfCancellationRequested();
            ArgumentNullException.ThrowIfNull(orderedResults);
            if (missBehavior is < InspectionMissBehavior.RetainSelection or > InspectionMissBehavior.ClearSelection)
            {
                throw new ArgumentOutOfRangeException(nameof(missBehavior));
            }

            var results = CaptureResults(orderedResults, cancellationToken);
            var currentIndex = -1;
            for (var index = 0; index < results.Length; index++)
            {
                if (results[index].Target.Equals(SelectedTarget))
                {
                    currentIndex = index;
                    break;
                }
            }

            cancellationToken.ThrowIfCancellationRequested();
            if (results.Length == 0)
            {
                if (missBehavior == InspectionMissBehavior.ClearSelection)
                {
                    SelectCore(null);
                }

                CurrentResult = null;
            }
            else
            {
                var chosen = results[(currentIndex + 1) % results.Length];
                SelectCore(chosen.Target);
                CurrentResult = chosen;
            }

            _activeQuery = null;
            return true;
        }
        finally
        {
            ExitMutation();
        }
    }

    /// <summary>Explicitly selects an exact target and invalidates older queries, even when the target is unchanged.</summary>
    /// <param name="target">Current-domain target, or null to select nothing while retaining back history.</param>
    /// <exception cref="ArgumentException">The target is from another domain or no domain is bound.</exception>
    /// <exception cref="InvalidOperationException">Another mutation is active.</exception>
    public void Select(InspectionTarget? target)
    {
        EnterMutation();
        try
        {
            if (target is not null && !ReferenceEquals(target.Domain, Domain))
            {
                throw new ArgumentException("The target belongs to another inspection domain.", nameof(target));
            }

            InvalidateCore();
            SelectCore(target);
        }
        finally
        {
            ExitMutation();
        }
    }

    /// <summary>Invalidates query evidence and restores the latest prior target without repushing the current target.</summary>
    /// <returns>True when a history entry was restored; false for empty history, while still invalidating pending queries.</returns>
    /// <exception cref="InvalidOperationException">Another mutation is active.</exception>
    public bool Back()
    {
        EnterMutation();
        try
        {
            InvalidateCore();
            if (HistoryCount == 0)
            {
                return false;
            }

            var index = (int)(((long)_historyStart + HistoryCount - 1) % _history.Length);
            SelectedTarget = _history[index];
            _history[index] = null;
            HistoryCount--;
            if (HistoryCount == 0)
            {
                _historyStart = 0;
            }

            return true;
        }
        finally
        {
            ExitMutation();
        }
    }

    /// <summary>Clears selection, history, evidence and pending queries while retaining the current domain.</summary>
    /// <exception cref="InvalidOperationException">Another mutation is active.</exception>
    public void Clear()
    {
        EnterMutation();
        try
        {
            ClearCore();
        }
        finally
        {
            ExitMutation();
        }
    }

    /// <summary>Copies and validates a bounded provider list before any selection mutation.</summary>
    /// <param name="orderedResults">Current provider list, potentially implemented by external code.</param>
    /// <param name="cancellationToken">Cancellation observed during materialization.</param>
    /// <returns>Owned immutable result references with unique exact-domain targets.</returns>
    private InspectionResult[] CaptureResults(IReadOnlyList<InspectionResult> orderedResults,
        CancellationToken cancellationToken)
    {
        var count = orderedResults.Count;
        if (count < 0 || count > _maximumResults)
        {
            throw new ArgumentException("The result count exceeds the inspection budget or is invalid.",
                nameof(orderedResults));
        }

        if (count == 0)
        {
            return [];
        }

        var copy = new InspectionResult[count];
        var occurrences = new HashSet<int>(count);
        for (var index = 0; index < count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var result = orderedResults[index];
            if (result is null || !ReferenceEquals(result.Target.Domain, Domain))
            {
                throw new ArgumentException("Every result must belong to the exact current domain.",
                    nameof(orderedResults));
            }

            if (!occurrences.Add(result.Target.OccurrenceIndex))
            {
                throw new ArgumentException("A result list must contain only one result per selectable target.",
                    nameof(orderedResults));
            }

            copy[index] = result;
        }

        return copy;
    }

    /// <summary>Changes target identity and retains only a distinct previous target in the bounded ring.</summary>
    /// <param name="target">Already validated next target, or null.</param>
    private void SelectCore(InspectionTarget? target)
    {
        if (SelectedTarget is { } previous && previous.Equals(target))
        {
            return;
        }

        if (SelectedTarget is { } prior && _history.Length != 0)
        {
            var index = (int)(((long)_historyStart + HistoryCount) % _history.Length);
            _history[index] = prior;
            if (HistoryCount < _history.Length)
            {
                HistoryCount++;
            }
            else
            {
                _historyStart = _historyStart == _history.Length - 1 ? 0 : _historyStart + 1;
            }
        }

        SelectedTarget = target;
    }

    /// <summary>Expires only context-bound query admission and hit evidence.</summary>
    private void InvalidateCore()
    {
        _activeQuery = null;
        CurrentResult = null;
    }

    /// <summary>Clears all retained target references without changing the stable bound domain.</summary>
    private void ClearCore()
    {
        InvalidateCore();
        SelectedTarget = null;
        Array.Clear(_history);
        _historyStart = 0;
        HistoryCount = 0;
    }

    /// <summary>Rejects concurrent or reentrant mutation before any observable state change.</summary>
    private void EnterMutation()
    {
        if (Interlocked.CompareExchange(ref _mutating, 1, 0) != 0)
        {
            throw new InvalidOperationException("Inspection mutations cannot overlap or reenter.");
        }
    }

    /// <summary>Releases mutation admission after either successful publication or failure.</summary>
    private void ExitMutation()
    {
        Volatile.Write(ref _mutating, 0);
    }
}
