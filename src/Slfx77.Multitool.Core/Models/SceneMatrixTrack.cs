using System.Numerics;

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
    }

    /// <summary>The exact target node, independent of repeated labels or mesh instances.</summary>
    public int NodeIndex { get; }

    /// <summary>Source key times in seconds.</summary>
    public IReadOnlyList<float> Times { get; }

    /// <summary>Authored local row-vector matrices, including shear and singular scale.</summary>
    public IReadOnlyList<Matrix4x4> Matrices { get; }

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
    /// <returns>A track sharing the original immutable matrices and times, including the unchanged native curve duration.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The node index is negative.</exception>
    internal SceneMatrixTrack WithNodeIndex(int nodeIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(nodeIndex);
        return new SceneMatrixTrack(this, nodeIndex);
    }
}
