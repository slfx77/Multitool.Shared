namespace Slfx77.Multitool.Core.Lifetime;

/// <summary>Releases already-retired resources independently and retains failed release actions for retry.</summary>
/// <remarks>
/// This owner-thread collection establishes no execution safety. Its caller must first retire all
/// users of these resources. Actions added during a release remain owned for a later call. Reentrant
/// disposal never executes the same action twice. Actions must support retry after partial failure.
/// Lower-numbered stages release dependents first; a failed stage retains every later prerequisite.
/// </remarks>
public sealed class RetiredResourceDisposal : IDisposable
{
    private readonly List<(Action Release, string Label, int Stage)> _pending = [];
    private readonly Action<string, Exception>? _report;
    private bool _releasing;
    private int _currentStage;
    private int _earliestAddedStage = int.MaxValue;

    /// <summary>Creates a retired-resource collection with an optional contained reporter.</summary>
    /// <param name="report">Diagnostic sink whose failure cannot interrupt independent releases.</param>
    public RetiredResourceDisposal(Action<string, Exception>? report = null) => _report = report;

    /// <summary>Gets whether any retired release remains owned.</summary>
    public bool HasPending => _pending.Count != 0 || _releasing;

    /// <summary>Transfers one already-retired disposable resource into the collection.</summary>
    /// <param name="resource">Owned resource, or null for an absent optional allocation.</param>
    /// <param name="label">Diagnostic ownership label.</param>
    /// <param name="stage">Nonnegative dependency stage; all earlier stages must succeed first.</param>
    public void Add(IDisposable? resource, string label, int stage = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(stage);
        if (resource is not null) { Add(() => resource.Dispose(), label, stage); }
    }

    /// <summary>Transfers one already-retired release action into the collection.</summary>
    /// <param name="release">Release action retaining its own captured resource identity.</param>
    /// <param name="label">Diagnostic ownership label.</param>
    /// <param name="stage">Nonnegative dependency stage; equal-stage siblings are independent.</param>
    public void Add(Action release, string label, int stage = 0)
    {
        ArgumentNullException.ThrowIfNull(release);
        ArgumentNullException.ThrowIfNull(label);
        ArgumentOutOfRangeException.ThrowIfNegative(stage);
        if (_releasing && stage < _currentStage)
        {
            throw new InvalidOperationException("A prerequisite stage has already begun; an earlier dependent cannot be transferred now.");
        }
        _pending.Add((release, label, stage));
        if (_releasing) { _earliestAddedStage = Math.Min(_earliestAddedStage, stage); }
    }

    /// <summary>Attempts independent siblings once; failures retain that action and every later prerequisite stage.</summary>
    public void Dispose()
    {
        if (_releasing || _pending.Count == 0) { return; }
        _releasing = true;
        _earliestAddedStage = int.MaxValue;
        var releases = _pending.OrderBy(static item => item.Stage).ToArray();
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
                try { item.Release(); }
                catch (Exception exception)
                {
                    _pending.Add(item);
                    failedStage ??= item.Stage;
                    (failures ??= []).Add(exception);
                    try { _report?.Invoke(item.Label, exception); }
                    catch (Exception) { /* A reporter must not skip an independent native release. */ }
                }
            }
        }
        finally { _releasing = false; _currentStage = 0; }
        if (failures is not null) { throw new AggregateException("Retired resource releases remain pending.", failures); }
    }
}
