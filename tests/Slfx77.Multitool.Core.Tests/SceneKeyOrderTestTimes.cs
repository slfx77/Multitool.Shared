using System.Collections;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Requests cancellation during a predictable source-key read.</summary>
internal sealed class SceneKeyOrderTestTimes : IReadOnlyList<float>
{
    private readonly int _cancelIndex;
    private readonly CancellationTokenSource _cancellation;
    private readonly IReadOnlyList<float> _times;

    /// <summary>Wraps source times with a deterministic cancellation point.</summary>
    /// <param name="times">The source times to expose unchanged.</param>
    /// <param name="cancellation">The caller-owned cancellation source.</param>
    /// <param name="cancelIndex">The source index whose read requests cancellation.</param>
    internal SceneKeyOrderTestTimes(IReadOnlyList<float> times, CancellationTokenSource cancellation, int cancelIndex)
    {
        _times = times;
        _cancellation = cancellation;
        _cancelIndex = cancelIndex;
    }

    /// <summary>Number of indexed reads completed by the caller.</summary>
    internal int ReadCount { get; private set; }

    /// <inheritdoc />
    public int Count => _times.Count;

    /// <inheritdoc />
    public float this[int index]
    {
        get
        {
            ReadCount++;
            if (index == _cancelIndex) _cancellation.Cancel();
            return _times[index];
        }
    }

    /// <inheritdoc />
    public IEnumerator<float> GetEnumerator()
    {
        for (var index = 0; index < Count; index++) yield return this[index];
    }

    /// <inheritdoc />
    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }
}
