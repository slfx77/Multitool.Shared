namespace Slfx77.Multitool.Media.Tests;

/// <summary>Records retirement of a dependent source lease without introducing additional decoder behavior.</summary>
internal sealed class PcmDecodedTestOwner : IAsyncDisposable
{
    private readonly List<string> _events;
    private readonly string _name;

    /// <summary>Associates this prerequisite with the PCM stream's ordered retirement log.</summary>
    /// <param name="name">The distinct lease name used by the test.</param>
    /// <param name="events">The shared chronological event list.</param>
    public PcmDecodedTestOwner(string name, List<string> events)
    {
        _name = name;
        _events = events;
    }

    /// <summary>Counts all attempts to release this prerequisite.</summary>
    public int DisposeCalls { get; private set; }

    /// <summary>Records when the decoder releases this dependent owner.</summary>
    public ValueTask DisposeAsync()
    {
        DisposeCalls++;
        _events.Add(_name);
        return ValueTask.CompletedTask;
    }
}
