// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Lifetime;

namespace Slfx77.Multitool.NativeRendering.Sample;

/// <summary>Retains color replacement cleanup until the stock frame owner supplies completion or definite-abort proof.</summary>
/// <remarks>
///     Previous uses of the old color must separately be drained before creating this wrapper.
///     An abandoned new recording alone cannot establish retirement for an old cached resource.
/// </remarks>
internal sealed class TriangleColorRetirement : IDisposable
{
    private readonly RetiredResourceDisposal _resources = new();

    /// <summary>Registers independent release attempts before ownership is transferred to the frame.</summary>
    /// <param name="candidate">Prepared new allocation which this frame may submit.</param>
    /// <param name="previous">Old allocation whose earlier uses have already drained before this frame.</param>
    internal TriangleColorRetirement(ResourceResidencyEntry<int, TriangleColorResource> candidate,
        ResourceResidencyEntry<int, TriangleColorResource>? previous)
    {
        _resources.Add(() => ReleaseRetiring(candidate), "replacement color");
        if (previous is not null)
        {
            _resources.Add(() => ReleaseRetiring(previous), "previous color");
        }
    }

    /// <summary>Attempts independent retired releases and preserves failures for the frame owner's retry.</summary>
    public void Dispose()
    {
        _resources.Dispose();
    }

    /// <summary>Releases only a no-longer-published entry, keeping successful residents in their cache.</summary>
    /// <param name="entry">Exact allocation identity whose relevant GPU uses have now retired.</param>
    private static void ReleaseRetiring(ResourceResidencyEntry<int, TriangleColorResource> entry)
    {
        if (entry.State == ResourceResidencyState.Retiring)
        {
            entry.ReleaseAfterRetirement();
        }
    }
}
