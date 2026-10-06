// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Models;

/// <summary>Finds bounded candidate repairs before adaptive certification, without producing accepted evidence.</summary>
internal static class ModelGltfGranny2RefinementDiscovery
{
    /// <summary>The existing maximum number of distinct requested native samples per refinement batch.</summary>
    internal const int MaximumRequests = 64;

    /// <summary>Visits distinct stored interior midpoint and quarter-point probes in actual emitted intervals.</summary>
    /// <param name="windows">Ordered nonoverlapping emitted-key intervals; gaps do not imply proof coverage.</param>
    /// <param name="requestIfFailed">Executes the unchanged singleton certificate and missing-key admission, returning true only for a new request.</param>
    /// <param name="chargeWork">The same cumulative conversion work owner, charged before each visit and probe.</param>
    /// <param name="token">Cancels before enumeration, callbacks and return.</param>
    /// <returns>Zero through 64 requests; zero still requires the separate complete adaptive clip proof.</returns>
    /// <exception cref="ArgumentNullException">An input or callback is null.</exception>
    /// <exception cref="ArgumentException">An interval is invalid or overlaps its predecessor.</exception>
    /// <exception cref="OperationCanceledException">Cancellation prevents a completed discovery result.</exception>
    /// <remarks>For K visited intervals, time is O(K) plus at most three charged singleton callbacks per
    /// interval; auxiliary storage is constant. Adjacent stored times have no interior probe. Callback and
    /// budget failures propagate unchanged. The caller retains requested keys under the existing allowance;
    /// this helper never caches source samples, changes tolerances or publishes fidelity evidence.</remarks>
    internal static int Collect(IEnumerable<(float First, float Last)> windows, Func<float, bool> requestIfFailed,
        Action<int> chargeWork, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(windows);
        ArgumentNullException.ThrowIfNull(requestIfFailed);
        ArgumentNullException.ThrowIfNull(chargeWork);
        token.ThrowIfCancellationRequested();
        var requested = 0;
        float? previous = null;
        foreach (var window in windows)
        {
            token.ThrowIfCancellationRequested();
            chargeWork(1);
            token.ThrowIfCancellationRequested();
            if (!float.IsFinite(window.First) || !float.IsFinite(window.Last) || window.First < 0 ||
                window.Last < window.First || previous is { } end && window.First < end)
                throw new ArgumentException("Discovery requires finite ordered nonoverlapping output intervals.", nameof(windows));
            previous = window.Last;
            if (!ModelGltfHierarchyWindows.TrySplit(window, out var middle)) continue;
            if (Visit(middle, requestIfFailed, chargeWork, token) && ++requested == MaximumRequests) return requested;
            if (ModelGltfHierarchyWindows.TrySplit((window.First, middle), out var left) &&
                Visit(left, requestIfFailed, chargeWork, token) && ++requested == MaximumRequests) return requested;
            if (ModelGltfHierarchyWindows.TrySplit((middle, window.Last), out var right) &&
                Visit(right, requestIfFailed, chargeWork, token) && ++requested == MaximumRequests) return requested;
        }
        token.ThrowIfCancellationRequested();
        return requested;
    }

    /// <summary>Charges and executes one isolated probe, preserving callback failures and cancellation.</summary>
    /// <param name="seconds">A strict interior stored time, distinct from the other probes in its interval.</param>
    /// <param name="requestIfFailed">The caller's unchanged certificate and request operation.</param>
    /// <param name="chargeWork">Persistent work accounting.</param><param name="token">Cancellation for this visit.</param>
    /// <returns>Whether the caller added a new eligible sample request.</returns>
    private static bool Visit(float seconds, Func<float, bool> requestIfFailed, Action<int> chargeWork, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        chargeWork(1);
        token.ThrowIfCancellationRequested();
        var requested = requestIfFailed(seconds);
        token.ThrowIfCancellationRequested();
        return requested;
    }
}
