// SPDX-License-Identifier: 0BSD

using System.Globalization;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Copies one influencing channel's widest local axis and already evaluated contraction terms.</summary>
/// <remarks>
///     Diagnostic only. The selected channel maximizes weight times remaining coordinate width; this is not
///     an additive attribution of the final output error. Matrix widths are maximum entry widths, not distances.
///     A constant number of these value snapshots fits inside the existing 16 KiB query reservation. No matrix,
///     scene or per-vertex array is retained, and neither arithmetic nor acceptance consumes these values.
/// </remarks>
internal readonly record struct BlendArmaturePointDiagnostic
{
    internal int Joint { get; init; }
    internal int Axis { get; init; }
    internal double Weight { get; init; }
    internal bool PointProof { get; init; }
    internal bool InverseWitness { get; init; }
    internal bool Completed { get; init; }
    internal B Input { get; init; }
    internal B Before { get; init; }
    internal B ReferenceBefore { get; init; }
    internal B ReferenceAfter { get; init; }
    internal B Candidate { get; init; }
    internal B After { get; init; }
    internal double TargetWorldResidual { get; init; }
    internal double PoseResidual { get; init; }
    internal double ChannelResidual { get; init; }
    internal double TransformResidual { get; init; }
    internal double InverseRestWidth { get; init; }
    internal double HelperWidth { get; init; }
    internal double JointWorldWidth { get; init; }
    internal double ArmatureInverseWidth { get; init; }
    internal B ModifierDelta { get; init; }
    internal B ModifierMoved { get; init; }
    internal B ModifierOutput { get; init; }
    internal bool JointContraction { get; init; }
    internal double JointContractionRadius { get; init; }
    internal B JointStageBefore { get; init; }
    internal B JointStageAfter { get; init; }
    internal BlendArmatureInputPointDiagnostic? InputContraction { get; init; }

    /// <summary>Selects the widest existing channel coordinate before optional contraction, without evaluating it again.</summary>
    internal static BlendArmaturePointDiagnostic Start(ReadOnlySpan<B> point, ReadOnlySpan<B> destination)
    {
        var axis = 0;
        for (var candidate = 1; candidate < 3; candidate++)
        {
            if (Width(destination[candidate]) > Width(destination[axis]))
            {
                axis = candidate;
            }
        }

        return new BlendArmaturePointDiagnostic
        {
            Axis = axis, Input = point[axis], Before = destination[axis], After = destination[axis]
        };
    }

    /// <summary>Measures only interval width for diagnostic ordering; this is not an admission bound.</summary>
    internal static double Width(B value)
    {
        return value.High - value.Low;
    }

    /// <summary>Summarizes already owned factor endpoints once during channel-proof preparation.</summary>
    internal static double MatrixWidth(BlendMatrixEnvelope matrix)
    {
        var width = 0d;
        foreach (var lane in matrix.Components)
        {
            width = Math.Max(width, Width(lane));
        }

        return width;
    }

    /// <summary>Labels local channel operands separately from the final output-space position diagnostic.</summary>
    internal string Describe()
    {
        return string.Create(CultureInfo.InvariantCulture,
                   $" Armature stage context: palette joint {Joint}, weight {Weight:R}, widest pre-refinement channel axis {(char)('X' + Axis)} (armature-local coordinates); point proof {PointProof}, inverse witness {InverseWitness}, completed {Completed}; input [{Input.Low:R}, {Input.High:R}]; channel before [{Before.Low:R}, {Before.High:R}], after [{After.Low:R}, {After.High:R}]; factor reference before inverse witness [{ReferenceBefore.Low:R}, {ReferenceBefore.High:R}], after [{ReferenceAfter.Low:R}, {ReferenceAfter.High:R}]; local residual radii target/world {TargetWorldResidual:R}, pose {PoseResidual:R}, channel {ChannelResidual:R}, point transform {TransformResidual:R}; joint-world stage before [{JointStageBefore.Low:R}, {JointStageBefore.High:R}], destination contraction {JointContraction} radius {JointContractionRadius:R}, after [{JointStageAfter.Low:R}, {JointStageAfter.High:R}]; candidate [{Candidate.Low:R}, {Candidate.High:R}]; maximum factor entry widths inverse rest {InverseRestWidth:R}, helper {HelperWidth:R}, joint world {JointWorldWidth:R}, armature inverse {ArmatureInverseWidth:R}; accumulated modifier delta [{ModifierDelta.Low:R}, {ModifierDelta.High:R}], moved [{ModifierMoved.Low:R}, {ModifierMoved.High:R}], mesh-local output [{ModifierOutput.Low:R}, {ModifierOutput.High:R}].") +
               InputContraction?.Describe();
    }
}
