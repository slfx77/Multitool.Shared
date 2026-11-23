// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Models;

/// <summary>Finds bounded candidate repairs before adaptive certification, without producing accepted evidence.</summary>
internal static class ModelGltfGranny2RefinementDiscovery
{
    /// <summary>The existing maximum number of distinct requested native samples per refinement batch.</summary>
    internal const int MaximumRequests = 64;

    /// <summary>Maximum optional interior singleton callbacks, including successful proofs that request no sample.</summary>
    internal const int MaximumProbes = 64;

    /// <summary>Checks initial clip endpoints or the last repaired batch before discovering more interior samples.</summary>
    /// <param name="stop">The complete finite nonnegative stored playback extent.</param>
    /// <param name="representedRequests">
    ///     The previous successful regeneration's requested times, or null for initial
    ///     endpoints.
    /// </param>
    /// <param name="requestIfFailed">The unchanged singleton certificate and missing-sample policy; true requests a repair.</param>
    /// <param name="chargeWork">Persistent accounting, charged before every actual singleton probe.</param>
    /// <param name="token">Cancels each key, callback and completed return.</param>
    /// <returns>True at the first new repair request; false does not establish any full-window evidence.</returns>
    /// <exception cref="ArgumentNullException">A callback is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The extent or a previous request is outside its finite admitted domain.</exception>
    /// <exception cref="NotSupportedException">
    ///     The previous batch exceeds its unchanged 64-request limit, or the callback
    ///     refuses a represented key.
    /// </exception>
    /// <exception cref="OperationCanceledException">Cancellation prevents a completed preflight.</exception>
    /// <remarks>
    ///     At most 64 exact distinct keys are probed; initial zero-duration clips probe positive zero once.
    ///     Exact deduplication uses 256 bytes of stack storage and O(R squared) integer comparisons for R at most 64,
    ///     plus the external singleton proof costs. No source samples or geometry evidence are cached. A failed
    ///     fully represented key preserves the caller's refusal instead of spawning another midpoint cascade.
    /// </remarks>
    internal static bool Preflight(float stop, IReadOnlyList<float>? representedRequests,
        Func<float, bool> requestIfFailed, Action<int> chargeWork, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(requestIfFailed);
        ArgumentNullException.ThrowIfNull(chargeWork);
        token.ThrowIfCancellationRequested();
        if (!float.IsFinite(stop) || stop < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(stop));
        }

        if (representedRequests is { Count: > MaximumRequests })
        {
            throw new NotSupportedException("Native refinement preflight exceeds its 64-request batch allowance.");
        }

        Span<int> visited = stackalloc int[MaximumRequests];
        var visitedCount = 0;
        var count = representedRequests?.Count ?? (stop > 0 ? 2 : 1);
        for (var index = 0; index < count; index++)
        {
            token.ThrowIfCancellationRequested();
            var seconds = index == 0 ? 0 : stop;
            if (representedRequests is not null)
            {
                seconds = representedRequests[index];
            }

            var bits = BitConverter.SingleToInt32Bits(seconds);
            if (!float.IsFinite(seconds) || bits < 0 || seconds > stop)
            {
                throw new ArgumentOutOfRangeException(nameof(representedRequests),
                    "Previous requests must fit the original finite nonnegative playback window.");
            }

            if (visited[..visitedCount].Contains(bits))
            {
                continue;
            }

            visited[visitedCount++] = bits;
            if (Visit(seconds, requestIfFailed, chargeWork, token))
            {
                return true;
            }
        }

        token.ThrowIfCancellationRequested();
        return false;
    }

    /// <summary>Visits distinct stored interior midpoint and quarter-point probes in actual emitted intervals.</summary>
    /// <param name="windows">Ordered nonoverlapping emitted-key intervals; gaps do not imply proof coverage.</param>
    /// <param name="requestIfFailed">
    ///     Executes the unchanged singleton certificate and missing-key admission, returning true
    ///     only for a new request.
    /// </param>
    /// <param name="chargeWork">The same cumulative conversion work owner, charged before each visit and probe.</param>
    /// <param name="token">Cancels before enumeration, callbacks and return.</param>
    /// <returns>Zero through 64 requests; zero still requires the separate complete adaptive clip proof.</returns>
    /// <exception cref="ArgumentNullException">An input or callback is null.</exception>
    /// <exception cref="ArgumentException">An interval is invalid or overlaps its predecessor.</exception>
    /// <exception cref="OperationCanceledException">Cancellation prevents a completed discovery result.</exception>
    /// <remarks>
    ///     For K visited intervals, time is O(K) plus at most 64 charged singleton callbacks overall,
    ///     with at most three per interval; auxiliary storage is constant. Passing and failing callbacks both
    ///     consume the probe allowance. Adjacent stored times have no interior probe. Callback and
    ///     budget failures propagate unchanged. The caller retains requested keys under the existing allowance;
    ///     this helper never caches source samples, changes tolerances or publishes fidelity evidence.
    /// </remarks>
    internal static int Collect(IEnumerable<(float First, float Last)> windows, Func<float, bool> requestIfFailed,
        Action<int> chargeWork, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(windows);
        ArgumentNullException.ThrowIfNull(requestIfFailed);
        ArgumentNullException.ThrowIfNull(chargeWork);
        token.ThrowIfCancellationRequested();
        var requested = 0;
        var probes = 0;
        float? previous = null;
        foreach (var window in windows)
        {
            token.ThrowIfCancellationRequested();
            chargeWork(1);
            token.ThrowIfCancellationRequested();
            if (!float.IsFinite(window.First) || !float.IsFinite(window.Last) || window.First < 0 ||
                window.Last < window.First || (previous is { } end && window.First < end))
            {
                throw new ArgumentException("Discovery requires finite ordered nonoverlapping output intervals.",
                    nameof(windows));
            }

            previous = window.Last;
            if (!ModelGltfHierarchyWindows.TrySplit(window, out var middle))
            {
                continue;
            }

            if (Visit(middle, requestIfFailed, chargeWork, token))
            {
                requested++;
            }

            if (++probes == MaximumProbes || requested == MaximumRequests)
            {
                return requested;
            }

            if (ModelGltfHierarchyWindows.TrySplit((window.First, middle), out var left))
            {
                if (Visit(left, requestIfFailed, chargeWork, token))
                {
                    requested++;
                }

                if (++probes == MaximumProbes || requested == MaximumRequests)
                {
                    return requested;
                }
            }

            if (ModelGltfHierarchyWindows.TrySplit((middle, window.Last), out var right))
            {
                if (Visit(right, requestIfFailed, chargeWork, token))
                {
                    requested++;
                }

                if (++probes == MaximumProbes || requested == MaximumRequests)
                {
                    return requested;
                }
            }
        }

        token.ThrowIfCancellationRequested();
        return requested;
    }

    /// <summary>Charges and executes one isolated probe, preserving callback failures and cancellation.</summary>
    /// <param name="seconds">An admitted stored time, including endpoints and previously requested repair keys.</param>
    /// <param name="requestIfFailed">The caller's unchanged certificate and request operation.</param>
    /// <param name="chargeWork">Persistent work accounting.</param>
    /// <param name="token">Cancellation for this visit.</param>
    /// <returns>Whether the caller added a new eligible sample request.</returns>
    private static bool Visit(float seconds, Func<float, bool> requestIfFailed, Action<int> chargeWork,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        chargeWork(1);
        token.ThrowIfCancellationRequested();
        var requested = requestIfFailed(seconds);
        token.ThrowIfCancellationRequested();
        return requested;
    }
}
