// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Reuses completed single-frame measurements during discovery and subdivision of one GLB clip candidate.</summary>
/// <remarks>Changing the destination channels creates a new instance. Only scalar maxima and the last rejected discovery vertex survive a measurement.
/// The limit covers the discovery budget and the preceding batch of requested keys. Additional points are evaluated
/// normally. A result for one exact Float32 time can never stand in for a neighboring time or a moving interval.</remarks>
internal sealed class ModelGltfGranny2ClipMeasurements(ModelGltfGranny2StaticEvidence evidence, ModelDocument derived,
    ModelGltfAnimationMap map, int clip)
{
    private const int MaximumPoints = ModelGltfGranny2RefinementDiscovery.MaximumProbes +
                                      ModelGltfGranny2RefinementDiscovery.MaximumRequests;
    private readonly Dictionary<int, ModelGltfGranny2GeometryWindow> _points = [];

    // This traversal hint is scoped to this exact source plan, written candidate, map and clip.
    private readonly ModelGltfGranny2DiscoveryProbe _discovery = new();

    internal ModelGltfGranny2GeometryWindow? MeasureDiscoveryPoint(float time, CancellationToken token)
    {
        return Measure(time, time, 0, token, _discovery);
    }

    /// <summary>Measures this closed time range and retains only complete singleton results for reuse.</summary>
    internal ModelGltfGranny2GeometryWindow? Measure(float first, float last, int pendingSiblings,
        CancellationToken token)
    {
        return Measure(first, last, pendingSiblings, token, null);
    }

    private ModelGltfGranny2GeometryWindow? Measure(float first, float last, int pendingSiblings,
        CancellationToken token, ModelGltfGranny2DiscoveryProbe? discovery)
    {
        token.ThrowIfCancellationRequested();
        var bits = BitConverter.SingleToInt32Bits(first);
        var singleton = bits == BitConverter.SingleToInt32Bits(last);
        if (singleton && _points.TryGetValue(bits, out var measured))
        {
            evidence.Progress.Begin(clip, (first, last), pendingSiblings);
            return measured;
        }

        var result = evidence.MeasureWindowForAdmission(derived, map, clip, first, last, pendingSiblings, token, discovery);
        if (singleton && result is not null && _points.Count < MaximumPoints)
        {
            _points.Add(bits, result);
        }

        return result;
    }
}
