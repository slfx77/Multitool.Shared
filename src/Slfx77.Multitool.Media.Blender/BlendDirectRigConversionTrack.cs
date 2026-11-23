// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using I = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Owns one actual direct track's source, constant conversion operands and stored destination properties.</summary>
/// <remarks>Only ideal conversion is enclosed. This is not a certificate of source runtime, Blender execution,
/// inverse-rest calculation, world composition, skinning, normals or save/reopen fidelity. Constant rest-only
/// bones without source tracks have no owner here and must be qualified separately by a later world proof.</remarks>
internal sealed class BlendDirectRigConversionTrack
{
    private readonly BlendDirectRigCurveBound _rotation;
    private readonly BlendDirectRigCurveBound _position;
    private readonly I[] _left;
    private readonly I[] _right;
    private readonly I[] _quaternionMap;
    private readonly I[] _firstRotation;
    private readonly I[] _helperPoint;
    private readonly I[] _translationResidual;
    private readonly float[] _scale;
    private readonly float _duration;

    /// <summary>Captures correspondence at the same point that the original converter emits its channel objects.</summary>
    internal BlendDirectRigConversionTrack(int sourceClip, int joint, SceneGranny2SrtCurve source,
        BlendDirectRigBoneMap map, BlendDirectRigPose rest, IReadOnlyList<BlendDirectRigChannel> channels, float duration)
    {
        SourceClip = sourceClip;
        Joint = joint;
        Source = source;
        _duration = duration;
        _left = BlendDirectRigConversionMath.Column(map.ConversionLeft);
        var shear = BlendDirectRigConversionMath.Column(map.ConversionScaleShear);
        _right = BlendDirectRigConversionMath.Multiply(shear, BlendDirectRigConversionMath.Column(map.ConversionHelper));
        _quaternionMap = map.QuaternionMap();
        _firstRotation = BlendDirectRigConversionMath.Rotation(map.SourceRotation.Select(I.Exact).ToArray());
        _helperPoint = BlendDirectRigConversionMath.Transform(shear,
            [I.Exact(map.ConversionHelper[12]), I.Exact(map.ConversionHelper[13]), I.Exact(map.ConversionHelper[14])], 3);
        var anchored = BlendDirectRigConversionMath.Transform(_left,
            BlendDirectRigConversionMath.Transform(_firstRotation, _helperPoint, 3), 3);
        _translationResidual = new I[3];
        for (var lane = 0; lane < 3; lane++)
        {
            _translationResidual[lane] = anchored[lane] + I.Exact(map.ConversionLeft[12 + lane]) - I.Exact(map.PositionOffset[lane]);
        }
        var rotation = channels.SingleOrDefault(static channel => channel.Property == "rotation_quaternion");
        var position = channels.SingleOrDefault(static channel => channel.Property == "location");
        var scale = channels.SingleOrDefault(static channel => channel.Property == "scale");
        if (scale is { Times.Count: not 1 })
        {
            throw new NotSupportedException("Ideal direct conversion requires the producer's constant signed scale.");
        }
        _scale = (scale?.Values ?? rest.Scale).ToArray();
        _rotation = new BlendDirectRigCurveBound(source.Rotation, source.SamplingPrecision, true,
            map.SourceRotation, rest.RotationQuaternion, rotation, duration,
            raw => BlendDirectRigConversionMath.Transform(_quaternionMap, raw, 4));
        var offset = map.PositionOffset.Select(I.Exact).ToArray();
        _position = new BlendDirectRigCurveBound(source.Translation, source.SamplingPrecision, false,
            map.SourcePosition, rest.Location, position, duration, raw =>
            {
                var result = BlendDirectRigConversionMath.Transform(_left, raw, 3);
                for (var lane = 0; lane < 3; lane++)
                {
                    result[lane] += offset[lane];
                }
                return result;
            });
    }

    /// <summary>The unchanged original clip ordinal.</summary>
    internal int SourceClip { get; }

    /// <summary>The original skin-palette joint slot.</summary>
    internal int Joint { get; }

    /// <summary>The exact immutable original native source, not a fitted or sampled replacement.</summary>
    internal SceneGranny2SrtCurve Source { get; }

    /// <summary>Bounds a complete authored cell or subinterval with separate error causes and no adaptive sampling.</summary>
    /// <exception cref="NotSupportedException">A knot is crossed, quaternion norm cannot be proved positive, or arithmetic is unbounded.</exception>
    /// <remarks>The complete cell's stored-control error is reused for subintervals. Runtime terms remain explicitly
    /// unqualified even when every reported ideal term is small. Cancellation publishes no partial result.</remarks>
    internal BlendDirectRigConversionBound Enclose(float start, float stop, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        if (!float.IsFinite(start) || !float.IsFinite(stop) || start < 0 || stop < start || stop > _duration)
        {
            throw new ArgumentOutOfRangeException(nameof(start), "The bound must lie inside the original clip.");
        }
        var rotation = _rotation.Enclose(start, stop, token);
        var position = _position.Enclose(start, stop, token);
        var linear = BlendDirectRigConversionMath.Linear(_left, _right, _quaternionMap, rotation.Raw, _scale);
        var rawError = I.Exact(2) * (I.Exact(rotation.ControlError) + I.Exact(rotation.TimeWarpError)); // Four scalar errors give Euclidean error <= 2e.
        if (!(rawError.High < linear.NormFloor))
        {
            throw new NotSupportedException("Stored quaternion controls cannot be proved nonzero over this complete cell.");
        }
        // ||normalize(a)-normalize(b)|| <= 2||a-b||/||a||; rotation-matrix entries differ by at most
        // twice this unit-quaternion distance. A difference of two proper rotations is also at most two per entry.
        var rotationError = I.Exact(4) * rawError / I.Exact(linear.NormFloor);
        var scaleMagnitude = _scale.Max(static value => Math.Abs((double)value));
        var channelMatrixError = (I.Exact(Math.Min(2, rotationError.High)) * I.Exact(scaleMagnitude)).High;
        var varyingRotation = BlendDirectRigConversionMath.Rotation(rotation.Raw);
        for (var lane = 0; lane < varyingRotation.Length; lane++)
        {
            varyingRotation[lane] -= _firstRotation[lane];
        }
        var helperMotion = BlendDirectRigConversionMath.Transform(_left,
            BlendDirectRigConversionMath.Transform(varyingRotation, _helperPoint, 3), 3);
        var result = new BlendDirectRigConversionBound(linear.Projection, linear.Normalization,
            Maximum(helperMotion), Maximum(_translationResidual), rotation.ControlError, rotation.TimeWarpError,
            BlendDirectRigConversionMath.Finite(channelMatrixError), position.ControlError, position.TimeWarpError,
            linear.NormFloor);
        _ = BlendDirectRigConversionMath.Finite(result.LinearComponentError);
        _ = BlendDirectRigConversionMath.Finite(result.TranslationComponentError);
        token.ThrowIfCancellationRequested();
        return result;
    }

    /// <summary>Publishes only a finite outward maximum of every component's absolute error.</summary>
    private static double Maximum(I[] value) => BlendDirectRigConversionMath.Finite(value.Max(static lane => lane.Magnitude()));
}
