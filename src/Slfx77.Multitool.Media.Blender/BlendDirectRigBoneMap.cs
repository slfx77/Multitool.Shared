// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Owns one clip's constant bind-to-pose map and its explicitly disclosed first-pose projection.</summary>
internal sealed class BlendDirectRigBoneMap
{
    private readonly double[] _positionMap;
    private readonly double[] _positionOffset;
    private readonly double[] _rotationMap;
    private readonly double[] _rotationConstant;
    private readonly double _sign;

    /// <summary>Projects constant linear bases while preserving original quaternion control amplitude.</summary>
    internal BlendDirectRigBoneMap(double[] leftRow, double[] helperRow, SceneGrannySrt first,
        Matrix4x4 firstLocal, IReadOnlyList<double> rawRotation, IReadOnlyList<double> rawPosition, double sign)
    {
        _sign = sign;
        ConversionLeft = Array.AsReadOnly(leftRow.ToArray());
        ConversionHelper = Array.AsReadOnly(helperRow.ToArray());
        ConversionScaleShear = Array.AsReadOnly(BlendDirectRigMath.Row(first.ScaleShear));
        SourceRotation = Array.AsReadOnly(rawRotation.ToArray());
        SourcePosition = Array.AsReadOnly(rawPosition.ToArray());
        var basis = BlendDirectRigMath.Multiply(BlendDirectRigMath.Multiply(helperRow,
            BlendDirectRigMath.Row(firstLocal)), leftRow);
        _positionMap = BlendDirectRigMath.ColumnLinear(leftRow);
        var mappedPosition = BlendDirectRigMath.Transform(_positionMap, rawPosition);
        _positionOffset = [basis[12] - mappedPosition[0], basis[13] - mappedPosition[1], basis[14] - mappedPosition[2]];
        _rotationMap = BlendDirectRigMath.Orthogonal(_positionMap);
        var right = BlendDirectRigMath.Orthogonal(BlendDirectRigMath.ColumnLinear(
            BlendDirectRigMath.Multiply(helperRow, BlendDirectRigMath.Row(first.ScaleShear))));
        _rotationConstant = BlendDirectRigMath.RotationConstant(_rotationMap, right, out _);
        var rotation = MapRotation(rawRotation);
        var rotationRow = BlendDirectRigMath.UnitRotationRow(rotation);
        var scale = new double[3];
        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < 3; column++)
            {
                scale[row] += basis[row * 4 + column] * rotationRow[row * 4 + column];
            }
            for (var column = 0; column < 3; column++)
            {
                ProjectionResidual = Math.Max(ProjectionResidual,
                    Math.Abs(basis[row * 4 + column] - scale[row] * rotationRow[row * 4 + column]));
            }
        }
        Pose = new BlendDirectRigPose(Array.AsReadOnly(BlendDirectRigChannelCurves.Store(new[] { basis[12], basis[13], basis[14] })),
            Array.AsReadOnly(BlendDirectRigChannelCurves.Store(rotation)), Array.AsReadOnly(BlendDirectRigChannelCurves.Store(scale)));
        AnchoredHelperTranslation = Math.Sqrt(helperRow[12] * helperRow[12] + helperRow[13] * helperRow[13] +
                                            helperRow[14] * helperRow[14]);
    }

    /// <summary>The first pose's local components; this does not establish later-time geometry fidelity.</summary>
    internal BlendDirectRigPose Pose { get; }

    /// <summary>The largest first-pose linear matrix component discarded by the TRS projection.</summary>
    internal double ProjectionResidual { get; }

    /// <summary>The magnitude of the bind helper translation anchored at the first pose.</summary>
    internal double AnchoredHelperTranslation { get; }

    /// <summary>The exact retained binary64 basis operands; their native-rest execution remains separately unqualified.</summary>
    internal IReadOnlyList<double> ConversionLeft { get; }

    /// <summary>The exact retained bind helper, including its rotating translation.</summary>
    internal IReadOnlyList<double> ConversionHelper { get; }

    /// <summary>The constant admitted source scale/shear operand.</summary>
    internal IReadOnlyList<double> ConversionScaleShear { get; }

    /// <summary>The original first raw XYZW input, retaining contribution sign and amplitude.</summary>
    internal IReadOnlyList<double> SourceRotation { get; }

    /// <summary>The original first translation used by the affine mapping.</summary>
    internal IReadOnlyList<double> SourcePosition { get; }

    /// <summary>Copies the actual affine offset without reconstructing it from an approximate pose.</summary>
    internal IReadOnlyList<double> PositionOffset => Array.AsReadOnly(_positionOffset);

    /// <summary>Encloses the exact linear quaternion mapping rather than sampling mapped quaternions.</summary>
    internal Slfx77.Multitool.Core.Models.Export.SceneClockInterval[] QuaternionMap() =>
        BlendDirectRigConversionMath.QuaternionMap(_rotationMap, _rotationConstant, _sign);

    /// <summary>Applies a constant affine position map; rotating helper offsets are deliberately a separate qualification concern.</summary>
    internal double[] MapPosition(IReadOnlyList<double> source)
    {
        var result = BlendDirectRigMath.Transform(_positionMap, source);
        for (var axis = 0; axis < 3; axis++)
        {
            result[axis] += _positionOffset[axis];
        }
        return result;
    }

    /// <summary>Applies a constant linear quaternion map, retaining original amplitude and the fixed contribution sign.</summary>
    internal double[] MapRotation(IReadOnlyList<double> source) =>
        BlendDirectRigMath.Rotation(_rotationMap, _rotationConstant, source, _sign);
}
