namespace Slfx77.Multitool.Core.Tests;

/// <summary>Holds presentation callbacks until a portable test explicitly advances the queue.</summary>
internal sealed class SortedTableTestQueue
{
    private readonly Queue<Action> _callbacks = new();

    /// <summary>Gets or sets whether the next scheduling request is accepted.</summary>
    public bool Accept { get; set; } = true;

    /// <summary>Gets the number of scheduling attempts, including refusals.</summary>
    public int EnqueueAttempts { get; private set; }

    /// <summary>Gets the number of accepted callbacks awaiting execution.</summary>
    public int PendingCount => _callbacks.Count;

    /// <summary>Records a scheduling request and retains its callback only when scheduling is accepted.</summary>
    /// <param name="callback">The callback supplied by the actual table projection.</param>
    /// <returns>True when the callback was retained; otherwise false.</returns>
    public bool TryEnqueue(Action callback)
    {
        EnqueueAttempts++;
        if (!Accept)
        {
            return false;
        }

        _callbacks.Enqueue(callback);
        return true;
    }

    /// <summary>Runs the finite set of callbacks pending at entry on the calling test thread.</summary>
    public void Drain()
    {
        var count = _callbacks.Count;
        for (var index = 0; index < count; index++)
        {
            _callbacks.Dequeue()();
        }
    }
}
