// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Owns one validated emitted-key partition reused by discovery and complete clip certification.</summary>
/// <remarks>
///     This owner belongs to the exact immutable written clip used for preparation. A changed candidate
///     requires a new owner. Equal-valued but independently owned time buffers are validated separately; only
///     the same immutable buffer can skip a repeated scan. No geometry evidence or source samples are cached.
/// </remarks>
internal sealed class ModelGltfGranny2AnimationPartition
{
    private const int MaximumRetainedTimeOwners = 1024;
    private readonly float[] _boundaries;

    /// <summary>Takes exclusive ownership of complete sorted boundaries after all key visits succeed.</summary>
    /// <param name="boundaries">Privately prepared boundaries including zero and the complete clip extent.</param>
    private ModelGltfGranny2AnimationPartition(float[] boundaries)
    {
        _boundaries = boundaries;
    }

    /// <summary>Validates distinct emitted time owners once and retains their complete boundary union.</summary>
    /// <param name="written">The exact written clip; its owned time buffers cannot change.</param>
    /// <param name="stop">Finite nonnegative complete output extent.</param>
    /// <param name="chargeWork">Persistent conversion accounting, charged before every actual key visit.</param>
    /// <param name="token">Cancels owner scans, callbacks, allocation and publication.</param>
    /// <returns>An immutable partition, published only after every independently owned buffer is validated.</returns>
    /// <exception cref="ArgumentNullException">The clip or work callback is null.</exception>
    /// <exception cref="NotSupportedException">The extent, a key or the existing emitted-key visit allowance is invalid.</exception>
    /// <exception cref="OperationCanceledException">Cancellation prevents publication.</exception>
    /// <remarks>
    ///     For C channels, K actually visited keys and U distinct boundaries, time is O(C + K log U)
    ///     and scratch is O(U + min(C, 1024)); the final owner retains U floats. K keeps the existing 1,048,576
    ///     limit, so U is at most K + 2. Once the bounded identity set fills, further owners are scanned without
    ///     retention. Duplicate values in distinct arrays are still charged and validated. Negative zero retains
    ///     the existing numeric-zero behavior; the seeded positive zero remains the first boundary. Work callback
    ///     failures propagate unchanged and completed charges are never rolled back.
    /// </remarks>
    internal static ModelGltfGranny2AnimationPartition Prepare(SceneAnimation written, float stop,
        Action<int> chargeWork, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(written);
        ArgumentNullException.ThrowIfNull(chargeWork);
        token.ThrowIfCancellationRequested();
        if (!float.IsFinite(stop) || stop < 0)
        {
            throw new NotSupportedException(
                "Native geometry conversion requires a finite nonnegative complete playback extent.");
        }

        var boundaries = new SortedSet<float> { 0, stop };
        var owners = new HashSet<IReadOnlyList<float>>(ReferenceEqualityComparer.Instance);
        var visits = 0;
        foreach (var times in written.TransformTracks.Select(static track => track.Times)
                     .Concat(written.MorphTracks.Select(static track => track.Times)))
        {
            token.ThrowIfCancellationRequested();
            if (owners.Contains(times))
            {
                continue;
            }

            foreach (var time in times)
            {
                token.ThrowIfCancellationRequested();
                chargeWork(1);
                token.ThrowIfCancellationRequested();
                if (++visits > ModelGltfHierarchyProof.MaximumNodePhaseVisits)
                {
                    throw new NotSupportedException("Native geometry partition exceeds 1,048,576 emitted-key visits.");
                }

                if (!float.IsFinite(time) || time < 0 || time > stop)
                {
                    throw new NotSupportedException(
                        "Emitted native geometry keys do not fit the original complete playback extent.");
                }

                boundaries.Add(time);
            }

            if (owners.Count < MaximumRetainedTimeOwners)
            {
                owners.Add(times);
            }
        }

        token.ThrowIfCancellationRequested();
        var owned = boundaries.ToArray();
        token.ThrowIfCancellationRequested();
        return new ModelGltfGranny2AnimationPartition(owned);
    }

    /// <summary>Enumerates the prepared gap-free intervals without rescanning or recharging emitted key buffers.</summary>
    /// <param name="token">Cancels before each interval, including a zero-duration clip.</param>
    /// <returns>Adjacent sorted boundaries, or the single zero-duration interval.</returns>
    /// <exception cref="OperationCanceledException">
    ///     The current enumeration was canceled; the immutable owner remains
    ///     reusable.
    /// </exception>
    /// <remarks>
    ///     Each enumeration takes O(U) time and O(1) auxiliary space. Its discovery/proof consumer
    ///     retains the existing separate interval, probe and geometry work charges.
    /// </remarks>
    internal IEnumerable<(float First, float Last)> Windows(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (_boundaries.Length == 1)
        {
            yield return (0, 0);
            yield break;
        }

        for (var index = 1; index < _boundaries.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            yield return (_boundaries[index - 1], _boundaries[index]);
        }
    }
}
