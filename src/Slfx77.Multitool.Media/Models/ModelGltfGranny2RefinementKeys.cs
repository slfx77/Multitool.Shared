// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Retains native samples and helper subdivisions only in native intervals containing new repair requests.</summary>
internal static class ModelGltfGranny2RefinementKeys
{
    /// <summary>
    ///     Merges native input keys, requests and helper times within their affected native intervals for fresh
    ///     resampling.
    /// </summary>
    /// <param name="prior">A completed factor owner with immutable sorted native input and helper times.</param>
    /// <param name="requested">Requested original output instants, including duplicates.</param>
    /// <param name="retainedBytes">Other live source/factor buffers sharing the unchanged working allowance.</param>
    /// <param name="chargeWork">Optional persistent accounting for each actual key or binary-search visit.</param>
    /// <param name="token">Cancels visits, callbacks and final publication.</param>
    /// <returns>
    ///     A privately owned sorted union retaining every original native key bit. Equal input/result counts mean no new
    ///     samples.
    /// </returns>
    /// <exception cref="ArgumentNullException">A required owner is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Retained bytes are negative or a requested instant is invalid.</exception>
    /// <exception cref="NotSupportedException">The existing key or working-memory allowance is exhausted.</exception>
    /// <exception cref="OperationCanceledException">Cancellation prevents publication.</exception>
    /// <remarks>
    ///     For N native keys, H helper keys, R requests, A affected native intervals, V helper keys
    ///     visited within those intervals and U union keys, work is O((N + R + V) log U + R log N + A log H),
    ///     assuming expected constant-time interval-set lookup; scratch is O(U + A). Only completed factor owners
    ///     qualify the unvisited sorted helper domain. Each affected native interval is scanned once even when
    ///     several requests belong to it; helper times elsewhere are not promoted. Existing native requests do
    ///     not expand intervals. Every distinct union key and retained interval index reserves 128 bytes before
    ///     insertion, covering tree/final-array storage and interval-set growth under the unchanged 65,536-key
    ///     and 128 MiB limits. Only times are taken from helper factors. The native sampler supplies every new value.
    /// </remarks>
    internal static float[] Merge(ModelGltfAnimatedAffineResult prior, IReadOnlyList<float> requested,
        long retainedBytes, Action<int>? chargeWork, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(prior);
        ArgumentNullException.ThrowIfNull(requested);
        ArgumentOutOfRangeException.ThrowIfNegative(retainedBytes);
        token.ThrowIfCancellationRequested();
        RequireBudget(retainedBytes, 0, 0);
        if (requested.Count > ModelGltfAnimatedAffineConversion.MaximumKeys)
        {
            throw new NotSupportedException("Native refinement exceeds the 65,536 requested-key visit budget.");
        }

        var native = prior.Input.Times;
        var helpers = prior.Times;
        var stop = native[^1];
        var union = new SortedSet<float>();
        var affected = new HashSet<int>();
        foreach (var seconds in native)
        {
            Visit(chargeWork, token);
            Add(union, seconds, stop, retainedBytes, 0);
        }

        foreach (var seconds in requested)
        {
            Visit(chargeWork, token);
            Add(union, seconds, stop, retainedBytes, affected.Count);
            var nativeIndex = Find(native, seconds, chargeWork, token);
            if (nativeIndex >= 0)
            {
                continue;
            }

            var interval = ~nativeIndex - 1;
            if (affected.Contains(interval))
            {
                continue;
            }

            RequireBudget(retainedBytes, union.Count, affected.Count + 1);
            affected.Add(interval);
            Visit(chargeWork, token);
            var first = Find(helpers, native[interval], chargeWork, token);
            Visit(chargeWork, token);
            var last = Find(helpers, native[interval + 1], chargeWork, token);
            if (first < 0)
            {
                first = ~first;
            }

            if (last < 0)
            {
                last = ~last - 1;
            }

            for (var index = first; index <= last; index++)
            {
                Visit(chargeWork, token);
                Add(union, helpers[index], stop, retainedBytes, affected.Count);
            }
        }

        token.ThrowIfCancellationRequested();
        var result = union.ToArray();
        token.ThrowIfCancellationRequested();
        return result;
    }

    /// <summary>Finds an exact stored key or complemented insertion index while charging every inspected element.</summary>
    /// <param name="keys">Sorted immutable keys from the completed prior owner.</param>
    /// <param name="seconds">Validated request.</param>
    /// <param name="chargeWork">Persistent visit accounting.</param>
    /// <param name="token">Cancels every comparison.</param>
    /// <returns>The matching index, or the bitwise complement of the first greater key's index.</returns>
    [SuppressMessage("Sonar", "S1244", Justification =
        "Only an identical stored output key denotes an existing native sample or an exact helper boundary.")]
    private static int Find(IReadOnlyList<float> keys, float seconds, Action<int>? chargeWork, CancellationToken token)
    {
        var first = 0;
        var last = keys.Count - 1;
        while (first <= last)
        {
            Visit(chargeWork, token);
            var middle = first + (last - first) / 2;
            var value = keys[middle];
            if (value.Equals(seconds))
            {
                return middle;
            }

            if (value < seconds)
            {
                first = middle + 1;
            }
            else
            {
                last = middle - 1;
            }
        }

        return ~first;
    }

    /// <summary>Validates a visited time and reserves bounded tree/final-array storage before inserting a distinct key.</summary>
    /// <param name="union">The private sorted union.</param>
    /// <param name="seconds">A visited native, requested or helper time.</param>
    /// <param name="stop">Complete original output extent.</param>
    /// <param name="retainedBytes">Caller storage reservation.</param>
    /// <param name="intervals">Already retained affected-interval indices.</param>
    private static void Add(SortedSet<float> union, float seconds, float stop, long retainedBytes, int intervals)
    {
        if (!float.IsFinite(seconds) || BitConverter.SingleToInt32Bits(seconds) < 0 || seconds > stop)
        {
            throw new ArgumentOutOfRangeException(nameof(seconds),
                "Refinement instants must fit the finite nonnegative complete output window.");
        }

        if (union.Contains(seconds))
        {
            return;
        }

        if (union.Count == ModelGltfAnimatedAffineConversion.MaximumKeys)
        {
            throw new NotSupportedException("Native refinement exceeds 65,536 distinct retained output keys.");
        }

        RequireBudget(retainedBytes, union.Count + 1, intervals);
        union.Add(seconds);
    }

    /// <summary>Reserves every live union node/final-array entry and amortized interval-set storage under the shared cap.</summary>
    /// <param name="retainedBytes">Other buffers live during the union.</param>
    /// <param name="keys">Distinct retained keys.</param>
    /// <param name="intervals">Distinct affected intervals, at most one fewer than the native input keys.</param>
    private static void RequireBudget(long retainedBytes, int keys, int intervals)
    {
        if (checked(retainedBytes + 128L * keys + 128L * intervals) >
            ModelGltfAnimatedAffineConversion.MaximumWorkingBytes)
        {
            throw new NotSupportedException("The combined animated affine plan exceeds its 128 MiB working allowance.");
        }
    }

    /// <summary>Charges one actual visit and observes cancellation both before and after caller accounting.</summary>
    /// <param name="chargeWork">Optional persistent work owner.</param>
    /// <param name="token">Cancellation for this visit.</param>
    private static void Visit(Action<int>? chargeWork, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        chargeWork?.Invoke(1);
        token.ThrowIfCancellationRequested();
    }
}
