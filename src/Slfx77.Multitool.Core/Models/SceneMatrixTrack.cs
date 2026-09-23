using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>An exact-node matrix channel that retains shear and native key-selection behavior.</summary>
public sealed class SceneMatrixTrack
{
    /// <summary>Copies authored matrix keys without reducing them to translation, rotation and diagonal scale.</summary>
    /// <param name="nodeIndex">The exact target node.</param>
    /// <param name="times">Finite source seconds. NextKey, LinearExtrapolatedEnd and QuadraticGranny2 permit nondecreasing knots
    /// outside playback; other policies require nonnegative, strictly increasing times.</param>
    /// <param name="matrices">One authored finite affine matrix per time.</param>
    /// <param name="interpolation">The explicit matrix sampling and endpoint policy.</param>
    /// <param name="curveDurationSeconds">Granny 2's finite nonnegative source duration, independent of playback duration.
    /// Zero uses the final source knot. Other interpolation policies require zero.</param>
    public SceneMatrixTrack(int nodeIndex, IEnumerable<float> times, IEnumerable<Matrix4x4> matrices,
        SceneMatrixInterpolation interpolation, float curveDurationSeconds = 0)
    {
        NodeIndex = nodeIndex;
        Times = SceneCollections.Copy(times);
        Matrices = SceneCollections.Copy(matrices);
        Interpolation = interpolation;
        CurveDurationSeconds = curveDurationSeconds;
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
}
