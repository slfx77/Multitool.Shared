// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Retains and samples one qualified Granny 2.4.0.10 noncycling, unit-weight local-pose track.</summary>
/// <remarks>
///     Original controls, bind components and arithmetic policies remain immutable. A present partial track
///     supplies identity defaults for absent channels; a present all-absent track is distinct from an omitted whole track.
///     This contract performs no retargeting, rest mapping, loop selection, root correction, layer blending or
///     decomposition.
///     Source samplers and pose finalization preserve native residual quaternion amplitude without exact normalization.
/// </remarks>
public sealed class SceneGranny2SrtCurve
{
    /// <summary>Retains source channels and prepares the original binding's quaternion contribution mode.</summary>
    /// <param name="bindFrame">The original finite target bind frame in scene row-vector convention.</param>
    /// <param name="translation">Optional three-component source positions; absence supplies zero.</param>
    /// <param name="rotation">Optional raw four-component XYZW controls; absence supplies identity.</param>
    /// <param name="scaleRows">Optional three width-three scale/shear row curves with identical degree and knot bits.</param>
    /// <param name="bindingPrecision">The operation precision used to select the original endpoint contribution mode.</param>
    /// <param name="samplingPrecision">The operation precision for curve sampling, pose finalization and x87 matrices.</param>
    /// <param name="cancellationToken">Cancels row validation, binding arithmetic and final publication.</param>
    /// <exception cref="ArgumentException">The bind frame, source widths or shared scale domain are invalid.</exception>
    /// <exception cref="ArgumentOutOfRangeException">An operation precision is undefined.</exception>
    /// <exception cref="ArithmeticException">Binding arithmetic cannot retain finite intermediates.</exception>
    /// <exception cref="OperationCanceledException">Preparation is canceled.</exception>
    /// <remarks>
    ///     Preparation takes O(scale control count) time and O(1) auxiliary ownership. Existing immutable
    ///     curve payloads are shared; scale rows use the scene's row-vector order without another transpose.
    /// </remarks>
    public SceneGranny2SrtCurve(SceneGrannySrt bindFrame, SceneGrannyCurve? translation,
        SceneGrannyCurve? rotation, IEnumerable<SceneGrannyCurve>? scaleRows,
        SceneGranny2Precision bindingPrecision, SceneGranny2Precision samplingPrecision,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        SceneGrannySrt.Validate(bindFrame, nameof(bindFrame));
        if (!Enum.IsDefined(bindingPrecision))
        {
            throw new ArgumentOutOfRangeException(nameof(bindingPrecision));
        }

        if (!Enum.IsDefined(samplingPrecision))
        {
            throw new ArgumentOutOfRangeException(nameof(samplingPrecision));
        }

        if (translation is not null && translation.ComponentCount != 3)
        {
            throw new ArgumentException("A Granny position curve requires three components.", nameof(translation));
        }

        if (rotation is not null && rotation.ComponentCount != 4)
        {
            throw new ArgumentException("A Granny quaternion curve requires four raw components.", nameof(rotation));
        }

        ScaleRows = SceneGrannyScaleRows.Own(scaleRows, cancellationToken);
        BindFrame = bindFrame;
        Translation = translation;
        Rotation = rotation;
        BindingPrecision = bindingPrecision;
        SamplingPrecision = samplingPrecision;
        var components = SceneGranny2TransformComponents.None;
        if (translation is not null)
        {
            components |= SceneGranny2TransformComponents.Translation;
        }

        if (rotation is not null)
        {
            components |= SceneGranny2TransformComponents.Rotation;
        }

        if (ScaleRows.Count != 0)
        {
            components |= SceneGranny2TransformComponents.ScaleShear;
        }

        Components = components;
        var first = Quaternion.Identity;
        var last = Quaternion.Identity;
        if (rotation is not null)
        {
            var controls = rotation.ControlPoints;
            var offset = (rotation.ControlPointCount - 1) * 4;
            first = new Quaternion(controls[0], controls[1], controls[2], controls[3]);
            last = new Quaternion(controls[offset], controls[offset + 1], controls[offset + 2], controls[offset + 3]);
        }

        QuaternionMode = SceneGranny2PoseMath.SelectQuaternionMode(first, last, bindFrame.Rotation,
            bindingPrecision, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>The original target bind frame, including quaternion amplitude and complete signed scale/shear.</summary>
    public SceneGrannySrt BindFrame { get; }

    /// <summary>The original position controls, or null for the present track's zero position.</summary>
    public SceneGrannyCurve? Translation { get; }

    /// <summary>The original raw quaternion controls, or null for identity before contribution and finalization.</summary>
    public SceneGrannyCurve? Rotation { get; }

    /// <summary>Zero or three immutable source row curves with shared degree and exact knot bit patterns.</summary>
    public IReadOnlyList<SceneGrannyCurve> ScaleRows { get; }

    /// <summary>The explicit source precision used when preparing the endpoint contribution mode.</summary>
    public SceneGranny2Precision BindingPrecision { get; }

    /// <summary>The explicit source precision for curve sampling, pose finalization and sampled frame matrices.</summary>
    public SceneGranny2Precision SamplingPrecision { get; }

    /// <summary>The native component bits derived from channel presence, including authored identity channels.</summary>
    public SceneGranny2TransformComponents Components { get; }

    /// <summary>The original binding's fixed or rest-relative sign mode, selected without changing any controls.</summary>
    public SceneGranny2QuaternionMode QuaternionMode { get; }

    /// <summary>Samples the unit-weight local pose and builds its separate native public composite matrix.</summary>
    /// <param name="seconds">Finite caller time before its explicit Float32 storage boundary.</param>
    /// <param name="cancellationToken">Cancels source sampling, pose finalization and matrix publication.</param>
    /// <returns>The finite row-vector local composite matrix; world composition remains a separate operation.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Time is nonfinite or outside a present multicontrol source domain.</exception>
    /// <exception cref="ArithmeticException">A required time store, divisor, intermediate or result cannot remain finite.</exception>
    /// <exception cref="OperationCanceledException">Sampling is canceled.</exception>
    public Matrix4x4 Sample(double seconds, CancellationToken cancellationToken = default)
    {
        return SampleFrame(seconds, cancellationToken).ToLocalMatrix(cancellationToken);
    }

    /// <summary>Samples unchanged channels and applies one unit-weight quaternion contribution and native pose finalization.</summary>
    /// <param name="seconds">Finite caller time; its Float32 value must lie in each present multicontrol source domain.</param>
    /// <param name="cancellationToken">Cancels before work, between source stages and before frame publication.</param>
    /// <returns>The finite stored local pose with presence bits and explicit sampling precision.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Time is nonfinite or outside a present multicontrol source domain.</exception>
    /// <exception cref="ArithmeticException">
    ///     Time cannot be stored as Float32, quaternion norm is zero, or required arithmetic
    ///     is invalid.
    /// </exception>
    /// <exception cref="OperationCanceledException">Sampling is canceled.</exception>
    /// <remarks>
    ///     Time is O(log(P) + log(Q) + log(S)) for present source control counts; auxiliary space is constant.
    ///     No domain error is clamped. Absent channels supply zero translation, identity rotation and identity scale,
    ///     while the identity quaternion still participates in contribution and pose finalization.
    /// </remarks>
    public SceneGranny2Frame SampleFrame(double seconds, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!double.IsFinite(seconds))
        {
            throw new ArgumentOutOfRangeException(nameof(seconds));
        }

        var sourceTime = (float)seconds;
        if (!float.IsFinite(sourceTime))
        {
            throw new ArithmeticException("Granny caller time cannot be stored as Float32.");
        }

        Span<float> values = stackalloc float[9];
        var position = Vector3.Zero;
        var orientation = Quaternion.Identity;
        var scale = Matrix4x4.Identity;
        if (Translation is { } translation)
        {
            SceneGranny2NumericSampler.Sample(translation, sourceTime, SamplingPrecision, values, cancellationToken);
            position = new Vector3(values[..3]);
        }

        if (Rotation is { } rotation)
        {
            orientation =
                SceneGranny2QuaternionSampler.Sample(rotation, sourceTime, SamplingPrecision, cancellationToken);
        }

        if (ScaleRows.Count != 0)
        {
            for (var row = 0; row < 3; row++)
            {
                SceneGranny2NumericSampler.Sample(ScaleRows[row], sourceTime, SamplingPrecision,
                    values.Slice(row * 3, 3), cancellationToken);
            }

            scale = new Matrix4x4(values[0], values[1], values[2], 0, values[3], values[4], values[5], 0,
                values[6], values[7], values[8], 0, 0, 0, 0, 1);
        }

        orientation = SceneGranny2PoseMath.AccumulateSingleRotation(orientation, BindFrame.Rotation,
            QuaternionMode, SamplingPrecision, cancellationToken);
        orientation =
            SceneGranny2PoseMath.NormalizeAccumulatedRotation(orientation, SamplingPrecision, cancellationToken);
        var result = new SceneGranny2Frame(new SceneGrannySrt(position, orientation, scale), Components,
            SamplingPrecision);
        cancellationToken.ThrowIfCancellationRequested();
        return result;
    }
}
