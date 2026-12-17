namespace Slfx77.Multitool.Core.Models;

/// <summary>An exact-node morph-weight track; no name matching or implicit frame rate is allowed.</summary>
public sealed class SceneMorphTrack
{
    /// <summary>Copies key times and key-major weights for one node's mesh targets.</summary>
    /// <param name="nodeIndex">The exact target node.</param>
    /// <param name="targetCount">Complete target count at each key.</param>
    /// <param name="times">Strictly increasing source seconds; signed values require an explicit clock.</param>
    /// <param name="weights">Key-major vectors, including both tangents for cubic interpolation.</param>
    /// <param name="interpolation">The declared source interpolation policy.</param>
    /// <param name="clock">Optional controller clock, composed after the containing clip clock.</param>
    /// <param name="tbcParameters">Named original TBC parameters, one per key; null for every other interpolation policy.</param>
    /// <param name="tbcEndpoints">
    ///     Explicit normalized-segment boundary tangents for a multi-key TBC curve; no engine endpoint
    ///     rule is inferred.
    /// </param>
    /// <param name="sourcePolicy">Optional original priority and evidence; sampling does not infer priority arbitration.</param>
    public SceneMorphTrack(int nodeIndex, int targetCount, IEnumerable<float> times,
        IEnumerable<float> weights, SceneInterpolation interpolation = SceneInterpolation.Linear,
        SceneAnimationClock? clock = null,
        IEnumerable<SceneTbcParameters>? tbcParameters = null, SceneTbcEndpointTangents? tbcEndpoints = null,
        SceneAnimationTrackSourcePolicy? sourcePolicy = null)
    {
        NodeIndex = nodeIndex;
        TargetCount = targetCount;
        Times = SceneCollections.Copy(times);
        Weights = SceneCollections.Copy(weights);
        Interpolation = interpolation;
        Clock = clock;
        TbcParameters = tbcParameters is null ? null : SceneCollections.Copy(tbcParameters);
        TbcEndpoints = tbcEndpoints;
        SourcePolicy = sourcePolicy;
    }

    /// <summary>Shares already owned immutable key buffers while retaining every field except the target node.</summary>
    /// <param name="source">The original track whose payload remains unchanged.</param>
    /// <param name="nodeIndex">The validated node index in the composed document.</param>
    private SceneMorphTrack(SceneMorphTrack source, int nodeIndex)
    {
        NodeIndex = nodeIndex;
        TargetCount = source.TargetCount;
        Times = source.Times;
        Weights = source.Weights;
        Interpolation = source.Interpolation;
        Clock = source.Clock;
        TbcParameters = source.TbcParameters;
        TbcEndpoints = source.TbcEndpoints;
        SourcePolicy = source.SourcePolicy;
    }

    /// <summary>The exact target node, including one specific instance of a shared mesh.</summary>
    public int NodeIndex { get; }

    /// <summary>The number of targets in each key.</summary>
    public int TargetCount { get; }

    /// <summary>Finite strictly increasing source seconds; negative times require an explicit clip or track clock.</summary>
    public IReadOnlyList<float> Times { get; }

    /// <summary>Key-major weights; cubic keys contain complete incoming-tangent, value and outgoing-tangent vectors.</summary>
    public IReadOnlyList<float> Weights { get; }

    /// <summary>Explicit interpolation, including authored cubic tangents without resampling.</summary>
    public SceneInterpolation Interpolation { get; }

    /// <summary>The optional controller clock applied after the containing clip clock, or directly when no clip clock exists.</summary>
    public SceneAnimationClock? Clock { get; }

    /// <summary>Original named parameters in exact key order; no clamping or positional bias/continuity substitution occurs.</summary>
    public IReadOnlyList<SceneTbcParameters>? TbcParameters { get; }

    /// <summary>
    ///     Caller-supplied first outgoing and last incoming normalized-segment tangents; these do not imply a particular
    ///     game's endpoint policy.
    /// </summary>
    public SceneTbcEndpointTangents? TbcEndpoints { get; }

    /// <summary>The exact original track policy, retained without changing the sampled target weights.</summary>
    public SceneAnimationTrackSourcePolicy? SourcePolicy { get; }

    /// <summary>Retargets this track without copying key times, morph values, or cubic tangents.</summary>
    /// <param name="nodeIndex">The nonnegative exact target node in the composed document.</param>
    /// <returns>A track sharing the original immutable payload and preserving target count and interpolation.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The node index is negative.</exception>
    internal SceneMorphTrack WithNodeIndex(int nodeIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(nodeIndex);
        return new SceneMorphTrack(this, nodeIndex);
    }
}
