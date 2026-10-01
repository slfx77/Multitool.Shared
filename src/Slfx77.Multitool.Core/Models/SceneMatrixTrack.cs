using System.Numerics;
using System.Text.Json.Serialization;

namespace Slfx77.Multitool.Core.Models;

/// <summary>An exact-node matrix channel that retains shear and native key-selection behavior.</summary>
public sealed class SceneMatrixTrack
{
    /// <summary>Copies authored matrix keys without reducing them to translation, rotation and diagonal scale.</summary>
    /// <param name="nodeIndex">The exact target node.</param>
    /// <param name="times">
    ///     Finite source seconds. NextKey, LinearExtrapolatedEnd and QuadraticGranny2 permit nondecreasing knots
    ///     outside playback; other policies require strictly increasing times, nonnegative unless an explicit clock is
    ///     supplied.
    /// </param>
    /// <param name="matrices">One authored finite affine matrix per time.</param>
    /// <param name="interpolation">The explicit matrix sampling and endpoint policy.</param>
    /// <param name="curveDurationSeconds">
    ///     Granny 2's finite nonnegative source duration, independent of playback duration.
    ///     Zero uses the final source knot. Other interpolation policies require zero.
    /// </param>
    /// <param name="clock">Optional source controller clock, composed after the containing clip clock.</param>
    /// <param name="sourcePolicy">Optional original priority and evidence; sampling does not infer priority arbitration.</param>
    public SceneMatrixTrack(int nodeIndex, IEnumerable<float> times, IEnumerable<Matrix4x4> matrices,
        SceneMatrixInterpolation interpolation, float curveDurationSeconds = 0, SceneAnimationClock? clock = null,
        SceneAnimationTrackSourcePolicy? sourcePolicy = null)
    {
        NodeIndex = nodeIndex;
        Times = SceneCollections.Copy(times);
        Matrices = SceneCollections.Copy(matrices);
        Interpolation = interpolation;
        Clock = clock;
        CurveDurationSeconds = curveDurationSeconds;
        SourcePolicy = sourcePolicy;
    }

    /// <summary>Retains a qualified Granny 1 source without inventing matrix keys or decomposing its affine result.</summary>
    /// <param name="nodeIndex">The exact target node, validated against the containing document.</param>
    /// <param name="grannySrt">Immutable raw source channels, bind frame and prepared native mapping.</param>
    /// <param name="clock">Optional source controller clock applied after the containing clip clock.</param>
    /// <param name="sourcePolicy">Optional original priority and evidence, without inferred layer arbitration.</param>
    /// <exception cref="ArgumentNullException">The typed source is null.</exception>
    public SceneMatrixTrack(int nodeIndex, SceneGranny1SrtCurve grannySrt, SceneAnimationClock? clock = null,
        SceneAnimationTrackSourcePolicy? sourcePolicy = null)
    {
        ArgumentNullException.ThrowIfNull(grannySrt);
        NodeIndex = nodeIndex;
        GrannySrt = grannySrt;
        Times = Array.Empty<float>();
        Matrices = Array.Empty<Matrix4x4>();
        Interpolation = SceneMatrixInterpolation.Granny1Srt;
        Clock = clock;
        SourcePolicy = sourcePolicy;
    }

    /// <summary>Retains a single full-weight Granny 2 source with its original controls and contribution policy.</summary>
    /// <param name="nodeIndex">The exact node carrying the original Granny 2 rest frame.</param>
    /// <param name="grannySrt">Immutable original channels and explicit binding/sampling precision.</param>
    /// <param name="clock">Optional source clock, applied before the curve's Float32 caller-time store.</param>
    /// <param name="sourcePolicy">Optional original source evidence.</param>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    public SceneMatrixTrack(int nodeIndex, SceneGranny2SrtCurve grannySrt, SceneAnimationClock? clock = null,
        SceneAnimationTrackSourcePolicy? sourcePolicy = null)
    {
        ArgumentNullException.ThrowIfNull(grannySrt);
        NodeIndex = nodeIndex;
        Granny2Srt = grannySrt;
        Times = Array.Empty<float>();
        Matrices = Array.Empty<Matrix4x4>();
        Interpolation = SceneMatrixInterpolation.Granny2Srt;
        Clock = clock;
        SourcePolicy = sourcePolicy;
    }

    /// <summary>Shares immutable source keys while retaining the exact matrix sampler and source curve duration.</summary>
    /// <param name="source">The original track whose payload remains unchanged.</param>
    /// <param name="nodeIndex">The validated node index in the composed document.</param>
    private SceneMatrixTrack(SceneMatrixTrack source, int nodeIndex)
    {
        NodeIndex = nodeIndex;
        Times = source.Times;
        Matrices = source.Matrices;
        Interpolation = source.Interpolation;
        Clock = source.Clock;
        CurveDurationSeconds = source.CurveDurationSeconds;
        SourcePolicy = source.SourcePolicy;
        GrannySrt = source.GrannySrt;
        Granny2Srt = source.Granny2Srt;
    }

    /// <summary>The exact target node, independent of repeated labels or mesh instances.</summary>
    public int NodeIndex { get; }

    /// <summary>Source key times in seconds, empty when the track retains a typed Granny SRT source.</summary>
    public IReadOnlyList<float> Times { get; }

    /// <summary>Authored local row-vector matrices, including shear and singular scale; empty for typed Granny SRT sources.</summary>
    public IReadOnlyList<Matrix4x4> Matrices { get; }

    /// <summary>The original qualified Granny 1 source, or null for ordinary authored matrix keys.</summary>
    public SceneGranny1SrtCurve? GrannySrt { get; }

    /// <summary>The original qualified Granny 2 source, kept separate from Granny 1 mapping and ordinary matrix keys.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SceneGranny2SrtCurve? Granny2Srt { get; }

    /// <summary>The exact matrix sampling convention.</summary>
    public SceneMatrixInterpolation Interpolation { get; }

    /// <summary>The source duration used by quadratic endpoint evaluation, or zero to use the final knot.</summary>
    public float CurveDurationSeconds { get; }

    /// <summary>The optional controller clock applied after the containing clip clock, or directly when no clip clock exists.</summary>
    public SceneAnimationClock? Clock { get; }

    /// <summary>The exact original track policy, retained without changing matrix interpolation or layer blending.</summary>
    public SceneAnimationTrackSourcePolicy? SourcePolicy { get; }

    /// <summary>Retargets a matrix channel without copying keys, changing interpolation, or decomposing authored transforms.</summary>
    /// <param name="nodeIndex">The nonnegative exact target node in the composed document.</param>
    /// <returns>A track sharing the original keys or typed source, including the unchanged native curve duration.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The node index is negative.</exception>
    internal SceneMatrixTrack WithNodeIndex(int nodeIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(nodeIndex);
        return new SceneMatrixTrack(this, nodeIndex);
    }
}
