namespace Slfx77.Multitool.Core.Models;

/// <summary>An exact-node morph-weight track; no name matching or implicit frame rate is allowed.</summary>
public sealed class SceneMorphTrack
{
    /// <summary>Copies key times and key-major weights for one node's mesh targets.</summary>
    public SceneMorphTrack(int nodeIndex, int targetCount, IEnumerable<float> times,
        IEnumerable<float> weights, SceneInterpolation interpolation = SceneInterpolation.Linear)
    {
        NodeIndex = nodeIndex;
        TargetCount = targetCount;
        Times = SceneCollections.Copy(times);
        Weights = SceneCollections.Copy(weights);
        Interpolation = interpolation;
    }

    /// <summary>The exact target node, including one specific instance of a shared mesh.</summary>
    public int NodeIndex { get; }
    /// <summary>The number of targets in each key.</summary>
    public int TargetCount { get; }
    /// <summary>Finite, nonnegative, strictly increasing seconds.</summary>
    public IReadOnlyList<float> Times { get; }
    /// <summary>Key-major weights with exactly time count times target count entries.</summary>
    public IReadOnlyList<float> Weights { get; }
    /// <summary>Explicit supported interpolation; native next-key and cubic tracks are not represented.</summary>
    public SceneInterpolation Interpolation { get; }
}
