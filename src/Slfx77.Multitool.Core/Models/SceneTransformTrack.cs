namespace Slfx77.Multitool.Core.Models;

/// <summary>
///     An exact-node local transform channel retaining its driven state, static values and original keys or source
///     curve.
/// </summary>
public sealed class SceneTransformTrack
{
    /// <summary>Copies key times and component values without baking or changing interpolation.</summary>
    /// <param name="nodeIndex">The exact target node, including a specific placement.</param>
    /// <param name="property">The translation, rotation or scale component.</param>
    /// <param name="times">
    ///     Ordinary key seconds, or empty for source curves and non-keyed states; signed ordinary keys require
    ///     an explicit clock.
    /// </param>
    /// <param name="values">
    ///     Ordinary key-major components, or empty for source curves and non-keyed states; cubic keys contain
    ///     incoming tangent, value, then outgoing tangent. Squad instead retains incoming inner quaternion, key, then outgoing
    ///     inner quaternion.
    /// </param>
    /// <param name="interpolation">The exact supported interpolation policy.</param>
    /// <param name="clock">Optional source controller clock, composed after the containing clip clock.</param>
    /// <param name="state">Whether this component uses its curve, holds a static value or does not drive the node.</param>
    /// <param name="staticValue">
    ///     The exact constant value or optional keyed fallback; null represents no authored static
    ///     value.
    /// </param>
    /// <param name="spline">The owned source B-spline payload, used only by a keyed BSpline track with empty key arrays.</param>
    /// <param name="tbcParameters">Named original TBC parameters, one per key; null for every other interpolation policy.</param>
    /// <param name="tbcEndpoints">
    ///     Explicit normalized-segment boundary tangents for a multi-key TBC curve; no engine endpoint
    ///     rule is inferred.
    /// </param>
    /// <param name="sourcePolicy">Optional original priority and evidence; sampling does not infer priority arbitration.</param>
    /// <param name="gamebryoSquadPolicy">
    ///     Required explicit nested normalization policy for GamebryoSquad; null for other
    ///     interpolation.
    /// </param>
    /// <param name="grannyCurve">
    ///     The original three-component controls for keyed Granny translation or scale;
    ///     ordinary key arrays must be empty. Quaternion curves require a separately qualified source policy.
    /// </param>
    public SceneTransformTrack(int nodeIndex, SceneTransformProperty property, IEnumerable<float> times,
        IEnumerable<float> values, SceneInterpolation interpolation = SceneInterpolation.Linear,
        SceneAnimationClock? clock = null,
        SceneAnimationChannelState state = SceneAnimationChannelState.Keyed, IEnumerable<float>? staticValue = null,
        SceneBSplineCurve? spline = null, IEnumerable<SceneTbcParameters>? tbcParameters = null,
        SceneTbcEndpointTangents? tbcEndpoints = null, SceneAnimationTrackSourcePolicy? sourcePolicy = null,
        SceneGamebryoSquadPolicy? gamebryoSquadPolicy = null, SceneGrannyCurve? grannyCurve = null)
    {
        NodeIndex = nodeIndex;
        Property = property;
        Times = SceneCollections.Copy(times);
        Values = SceneCollections.Copy(values);
        Interpolation = interpolation;
        Clock = clock;
        State = state;
        StaticValue = staticValue is null ? null : SceneCollections.Copy(staticValue);
        Spline = spline;
        TbcParameters = tbcParameters is null ? null : SceneCollections.Copy(tbcParameters);
        TbcEndpoints = tbcEndpoints;
        SourcePolicy = sourcePolicy;
        GamebryoSquadPolicy = gamebryoSquadPolicy;
        GrannyCurve = grannyCurve;
    }

    /// <summary>Shares the owned immutable key buffers while retaining the component and interpolation declarations.</summary>
    /// <param name="source">The original track whose payload remains unchanged.</param>
    /// <param name="nodeIndex">The validated node index in the composed document.</param>
    private SceneTransformTrack(SceneTransformTrack source, int nodeIndex)
    {
        NodeIndex = nodeIndex;
        Property = source.Property;
        Times = source.Times;
        Values = source.Values;
        Interpolation = source.Interpolation;
        Clock = source.Clock;
        TbcParameters = source.TbcParameters;
        TbcEndpoints = source.TbcEndpoints;
        State = source.State;
        StaticValue = source.StaticValue;
        Spline = source.Spline;
        SourcePolicy = source.SourcePolicy;
        GamebryoSquadPolicy = source.GamebryoSquadPolicy;
        GrannyCurve = source.GrannyCurve;
    }

    /// <summary>Shares an owned time buffer and copies values for an independent ordinary keyed channel.</summary>
    /// <param name="timeOwner">The sealed track owning the immutable key times.</param>
    /// <param name="nodeIndex">The exact destination node.</param>
    /// <param name="property">The destination transform component.</param>
    /// <param name="values">The new channel's key-major components.</param>
    /// <param name="interpolation">The new channel's explicit interpolation policy.</param>
    private SceneTransformTrack(SceneTransformTrack timeOwner, int nodeIndex, SceneTransformProperty property,
        IEnumerable<float> values, SceneInterpolation interpolation)
    {
        ArgumentNullException.ThrowIfNull(timeOwner);
        NodeIndex = nodeIndex;
        Property = property;
        Times = timeOwner.Times;
        Values = SceneCollections.Copy(values);
        Interpolation = interpolation;
        State = SceneAnimationChannelState.Keyed;
    }

    /// <summary>The exact target node; labels are not identities.</summary>
    public int NodeIndex { get; }

    /// <summary>The single authored local component targeted by this channel.</summary>
    public SceneTransformProperty Property { get; }

    /// <summary>The source key times in seconds.</summary>
    public IReadOnlyList<float> Times { get; }

    /// <summary>Owned key-major values, cubic source tangents, or Squad incoming/key/outgoing quaternion triples.</summary>
    public IReadOnlyList<float> Values { get; }

    /// <summary>The interpolation policy; no fallback to linear is permitted.</summary>
    public SceneInterpolation Interpolation { get; }

    /// <summary>The optional controller clock applied after the containing clip clock, or directly when no clip clock exists.</summary>
    public SceneAnimationClock? Clock { get; }

    /// <summary>The exact driven state; NotDriven contributes neither a sampled value nor layer weight.</summary>
    public SceneAnimationChannelState State { get; }

    /// <summary>The original constant or keyed fallback components; sampling a keyed curve never substitutes this fallback.</summary>
    public IReadOnlyList<float>? StaticValue { get; }

    /// <summary>Original B-spline controls and source interval, without expanded synthetic keys.</summary>
    public SceneBSplineCurve? Spline { get; }

    /// <summary>Original named parameters in exact key order; no clamping or positional bias/continuity substitution occurs.</summary>
    public IReadOnlyList<SceneTbcParameters>? TbcParameters { get; }

    /// <summary>
    ///     Caller-supplied first outgoing and last incoming normalized-segment tangents; these do not imply a particular
    ///     game's endpoint policy.
    /// </summary>
    public SceneTbcEndpointTangents? TbcEndpoints { get; }

    /// <summary>The exact original track policy, retained independently from runtime animation-layer weights.</summary>
    public SceneAnimationTrackSourcePolicy? SourcePolicy { get; }

    /// <summary>The declared nested normalization policy, retained even when its platform sampler is unsupported.</summary>
    public SceneGamebryoSquadPolicy? GamebryoSquadPolicy { get; }

    /// <summary>Owned raw translation or scale controls, exact knot selection and independent terminal interval.</summary>
    public SceneGrannyCurve? GrannyCurve { get; }

    /// <summary>Creates an ordinary keyed channel sharing only an existing track's immutable key times.</summary>
    /// <param name="timeOwner">The sealed track whose defensively copied time buffer is reused.</param>
    /// <param name="nodeIndex">The exact destination node, independent of the time owner.</param>
    /// <param name="property">The new channel's translation, rotation or scale component.</param>
    /// <param name="values">New key-major components, defensively copied without changing their encodings.</param>
    /// <param name="interpolation">The new channel's explicit ordinary-key interpolation policy.</param>
    /// <returns>A keyed track with shared times, separately owned values and no inherited source metadata.</returns>
    /// <remarks>
    ///     Source clocks, fallbacks, curves and policies are not inherited. As with the copying constructor,
    ///     scene validation checks the resulting key layout and interpolation; signed keys still require an applicable clock.
    /// </remarks>
    /// <exception cref="ArgumentNullException">The time owner or values are null.</exception>
    public static SceneTransformTrack CreateKeyedWithSharedTimes(SceneTransformTrack timeOwner, int nodeIndex,
        SceneTransformProperty property, IEnumerable<float> values, SceneInterpolation interpolation)
    {
        return new SceneTransformTrack(timeOwner, nodeIndex, property, values, interpolation);
    }

    /// <summary>Retargets a component channel without copying its key times, values, or cubic tangents.</summary>
    /// <param name="nodeIndex">The nonnegative exact target node in the composed document.</param>
    /// <returns>A track sharing the original immutable payload and preserving component and interpolation.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The node index is negative.</exception>
    internal SceneTransformTrack WithNodeIndex(int nodeIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(nodeIndex);
        return new SceneTransformTrack(this, nodeIndex);
    }
}
