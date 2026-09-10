namespace Slfx77.Multitool.WinUI.Rendering;

/// <summary>Releases already-retired resources independently and retains failed release actions for retry.</summary>
/// <remarks>
/// This UI-thread collection establishes no GPU safety. Its caller must first prove completion or
/// device termination. Actions added during a release remain owned for a later call. Reentrant
/// disposal never executes the same action twice. Actions must support retry after partial failure.
/// </remarks>
public sealed class NativeResourceDisposal : IDisposable
{
    private readonly List<(Action Release, string Label)> _pending = [];
    private readonly Action<string, Exception>? _report;
    private bool _releasing;

    /// <summary>Creates a retired-resource collection with an optional contained reporter.</summary>
    /// <param name="report">Diagnostic sink whose failure cannot interrupt independent releases.</param>
    public NativeResourceDisposal(Action<string, Exception>? report = null) => _report = report;

    /// <summary>Gets whether any retired release remains owned.</summary>
    public bool HasPending => _pending.Count != 0 || _releasing;

    /// <summary>Transfers one already-retired disposable resource into the collection.</summary>
    /// <param name="resource">Owned resource, or null for an absent optional allocation.</param>
    /// <param name="label">Diagnostic ownership label.</param>
    public void Add(IDisposable? resource, string label)
    {
        if (resource is not null) { Add(() => resource.Dispose(), label); }
    }

    /// <summary>Transfers one already-retired release action into the collection.</summary>
    /// <param name="release">Release action retaining its own captured resource identity.</param>
    /// <param name="label">Diagnostic ownership label.</param>
    public void Add(Action release, string label)
    {
        ArgumentNullException.ThrowIfNull(release);
        ArgumentNullException.ThrowIfNull(label);
        _pending.Add((release, label));
    }

    /// <summary>Attempts every pending action once, retaining each failure and reporting their aggregate.</summary>
    public void Dispose()
    {
        if (_releasing || _pending.Count == 0) { return; }
        _releasing = true;
        var releases = _pending.ToArray();
        _pending.Clear();
        List<Exception>? failures = null;
        try
        {
            foreach (var item in releases)
            {
                try { item.Release(); }
                catch (Exception exception)
                {
                    _pending.Add(item);
                    (failures ??= []).Add(exception);
                    try { _report?.Invoke(item.Label, exception); }
                    catch (Exception) { /* A reporter must not skip an independent native release. */ }
                }
            }
        }
        finally { _releasing = false; }
        if (failures is not null) { throw new AggregateException("Native resource releases remain pending.", failures); }
    }
}
