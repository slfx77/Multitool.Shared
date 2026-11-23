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
    /// <summary>Reports the wrapped key-time count without performing an indexed read.</summary>
    public int Count => _times.Count;

    /// <inheritdoc />
    /// <summary>
    ///     Counts each indexed read and requests cancellation when it reaches the configured index before forwarding the
    ///     underlying value.
    /// </summary>
    /// <param name="index">The key-time index to read.</param>
    public float this[int index]
    {
        get
        {
            ReadCount++;
            if (index == _cancelIndex)
            {
                _cancellation.Cancel();
            }

            return _times[index];
        }
    }

    /// <inheritdoc />
    /// <summary>
    ///     Enumerates through this fixture indexer so iteration preserves its read counting and configured cancellation
    ///     point.
    /// </summary>
    /// <returns>The lazy key-time sequence with the same side effects as indexed reads.</returns>
    public IEnumerator<float> GetEnumerator()
    {
        for (var index = 0; index < Count; index++)
        {
            yield return this[index];
        }
    }

    /// <inheritdoc />
    /// <summary>Routes non-generic enumeration through the side-effect-observing generic iterator.</summary>
    /// <returns>The iterator that counts reads and requests cancellation at the configured index.</returns>
    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }
}
