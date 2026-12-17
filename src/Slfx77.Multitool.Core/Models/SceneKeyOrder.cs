namespace Slfx77.Multitool.Core.Models;

/// <summary>Selects original scene key indices using an explicit last-key-at-each-time policy.</summary>
public static class SceneKeyOrder
{
    /// <summary>Returns the last source index at each exact time, ordered by ascending time.</summary>
    /// <param name="times">Finite nonnegative key times in any order; the source is not modified and may be empty.</param>
    /// <param name="cancellationToken">Cancellation checked while scanning source keys and copying ordered indices.</param>
    /// <returns>An owned read-only list containing one original index per distinct time.</returns>
    /// <remarks>
    ///     Exact equal times select the greatest source index, with positive and negative zero treated as the same time.
    ///     For N source keys and U distinct times, processing uses O(N log U + U) time and O(U) auxiliary storage.
    ///     This selection policy does not validate or change a scene track's interpolation semantics.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="times" /> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A source time is negative or not finite.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken" /> was canceled.</exception>
    public static IReadOnlyList<int> LastAtEachTime(IReadOnlyList<float> times,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(times);
        cancellationToken.ThrowIfCancellationRequested();
        var lastIndices = new SortedDictionary<float, int>();
        var count = times.Count;
        for (var index = 0; index < count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var time = times[index];
            if (!float.IsFinite(time) || time < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(times), "Scene key times must be finite and nonnegative.");
            }

            lastIndices[time] = index;
        }

        cancellationToken.ThrowIfCancellationRequested();
        var indices = new int[lastIndices.Count];
        var outputIndex = 0;
        foreach (var index in lastIndices.Values)
        {
            cancellationToken.ThrowIfCancellationRequested();
            indices[outputIndex++] = index;
        }

        cancellationToken.ThrowIfCancellationRequested();
        return Array.AsReadOnly(indices);
    }
}
