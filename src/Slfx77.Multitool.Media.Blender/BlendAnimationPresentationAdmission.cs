// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Qualifies native node animation on and under camera-facing nodes once per document.</summary>
/// <remarks>
///     <para>
///         The importer splits every camera-facing node (a typed billboard, or a legacy presentation billboard) into a
///         controller object that keeps the node identity, the exact source transform and every action, and a presentation
///         child <c>&lt;name&gt;.mt_facing</c> that holds the facing constraint; a nonzero document-space anchor is a
///         <c>COPY_LOCATION</c> offset constraint on that child in the root's space, so it stays a document offset from
///         the
///         sampled node origin under any animated basis; a constant pivot empty <c>&lt;name&gt;.mt_pivot</c> under the
///         child
///         carries a nonidentity pivot or shear residual, and the node's children and primitives hang below. A
///         camera-facing
///         node without authored TRS keeps its decomposed controller in every package version (its shear residual on the
///         pivot
///         empty, as in a static package), and a complete-matrix track on it keys the controller's location.
///     </para>
///     <para>
///         One typed refusal remains, returned only for a clip that is otherwise admissible and then refusing the whole
///         export from <see cref="BlendAnimationAdmission.Validate" />: a complete-matrix track or post-transform that
///         changes a
///         camera-facing node's own linear basis (keys that keep the rest basis pass
///         <see cref="SceneBillboardAnimationAdmission.PreservesBasis" /> and are admitted). Rotation or a non-uniform
///         ancestor
///         scale that reaches a constrained camera-facing node is published and reported per clip (<see cref="Effects" />
///         ),
///         since the source's composition of a pre-facing basis with its facing is not established. The same refusal is
///         restated by <c>_animation_presentation_check</c> in <c>Python/import_model.py</c>.
///     </para>
/// </remarks>
internal sealed class BlendAnimationPresentationAdmission
{
    /// <summary>The refusal for a basis-changing complete-matrix track on a camera-facing node.</summary>
    internal const string MatrixBasisReason =
        "A complete-matrix track that changes a camera-facing node's linear basis needs a per-key rigid-basis qualification that is not implemented; keys that keep the rest basis are admitted.";

    /// <summary>
    ///     The angle within which a held Euler rotation counts as the rest rotation (the composed Euler angles and the
    ///     authored quaternion are two Float32 encodings of one orientation, which never agree bit for bit).
    /// </summary>
    internal const double RestRotationToleranceRadians = 1e-6;

    private readonly bool[] _cameraFacing;

    private readonly ModelDocument _document;
    private readonly int[] _parents;
    private readonly Matrix4x4[] _worlds;

    /// <summary>Retains one scan of the document's camera-facing nodes.</summary>
    /// <param name="document">The validated document.</param>
    /// <param name="cameraFacing">Per node, whether it is camera-facing.</param>
    /// <param name="parents">Per node, its parent index or -1.</param>
    /// <param name="worlds">The rest document worlds, or empty when no camera-facing node is animated.</param>
    private BlendAnimationPresentationAdmission(ModelDocument document, bool[] cameraFacing, int[] parents,
        Matrix4x4[] worlds)
    {
        _document = document;
        _cameraFacing = cameraFacing;
        _parents = parents;
        _worlds = worlds;
    }

    /// <summary>Scans the document's nodes once for reuse across all of its clips.</summary>
    /// <param name="document">The structurally validated document.</param>
    /// <param name="token">Cancels the node traversal.</param>
    /// <returns>The reusable qualification.</returns>
    internal static BlendAnimationPresentationAdmission Create(ModelDocument document, CancellationToken token)
    {
        var count = document.Nodes.Count;
        var cameraFacing = new bool[count];
        var parents = new int[count];
        Array.Fill(parents, -1);
        if (document.Animations.Count == 0)
        {
            return new BlendAnimationPresentationAdmission(document, cameraFacing, parents, []);
        }

        var any = false;
        for (var index = 0; index < count; index++)
        {
            token.ThrowIfCancellationRequested();
            var node = document.Nodes[index];
            foreach (var child in node.Children)
            {
                parents[child] = index;
            }

            cameraFacing[index] = BlendBillboardConstraints.IsCameraFacing(node);
            any |= cameraFacing[index];
        }

        return new BlendAnimationPresentationAdmission(document, cameraFacing, parents,
            any ? BlendAdmission.WorldMatrices(document) : []);
    }

    /// <summary>The typed presentation refusal among a clip's driven node curves.</summary>
    /// <param name="clip">The exact source clip.</param>
    /// <param name="token">Cancels curve traversal and the key scans.</param>
    /// <returns>The refusal reason, or null when every curve composes with camera-facing presentation.</returns>
    /// <remarks>
    ///     Callers consult this only after the clip's ordinary reason is null, so a clip that is dropped or refused for
    ///     another reason keeps that reason (<see cref="BlendAnimationAdmission.Unsupported" />).
    /// </remarks>
    internal string? Unsupported(SceneAnimation clip, CancellationToken token)
    {
        foreach (var curve in BlendAnimationCurves.Enumerate(clip))
        {
            token.ThrowIfCancellationRequested();
            if (curve.State != SceneAnimationChannelState.NotDriven && Unsupported(curve, token) is { } reason)
            {
                return reason;
            }
        }

        return null;
    }

    /// <summary>The typed presentation refusal for one driven curve.</summary>
    /// <param name="curve">A driven source curve.</param>
    /// <param name="token">Cancels the matrix-key comparison.</param>
    /// <returns>
    ///     <see cref="MatrixBasisReason" /> for a basis-changing complete matrix or post-transform on a camera-facing
    ///     node, else null.
    /// </returns>
    internal string? Unsupported(BlendAnimationCurve curve, CancellationToken token)
    {
        if (curve.Target is not null || curve.Property is not ("LocalMatrix" or "PostTransform"))
        {
            return null;
        }

        return _cameraFacing[curve.Node] && ChangesBasis(curve, token) ? MatrixBasisReason : null;
    }

    /// <summary>
    ///     Writes the rest basis lanes exactly into the lowered keys of an admitted complete-matrix track on a
    ///     camera-facing node.
    /// </summary>
    /// <param name="curve">A driven source curve.</param>
    /// <param name="values">The lowered buffer <see cref="BlendAnimationCurves.Lower" /> returned for it.</param>
    /// <param name="interpolation">The lowered policy (CUBICSPLINE keys hold incoming, value and outgoing lanes).</param>
    /// <param name="token">Cancels the basis check and the copy.</param>
    /// <returns>
    ///     The same buffer, or a copy whose lanes other than M41..M43 equal the rest local matrix bit for bit (and whose
    ///     cubic derivatives there are zero), for a <c>LocalMatrix</c> curve on a camera-facing node whose every source key
    ///     keeps
    ///     the rest basis.
    /// </returns>
    /// <remarks>
    ///     Every source key holds those lanes at the rest values, so every value the source curve takes there is the
    ///     rest value; the lowering samples inserted times (window boundaries, <c>BitDecrement</c> of a key, clock retiming)
    ///     through <c>Matrix4x4.Lerp</c>, whose (1 - t) a + t b form can round an equal pair off by one unit in the last
    ///     place.
    ///     The importer re-checks the packaged lanes against the rest with exact equality, so admission (which reads the
    ///     source
    ///     keys) and the importer agree by construction. Both <see cref="BlendAnimationAdmission.Validate" /> and the package
    ///     mapper apply it to the same lowered buffer.
    /// </remarks>
    internal IReadOnlyList<float> Pin(BlendAnimationCurve curve, IReadOnlyList<float> values,
        SceneInterpolation interpolation,
        CancellationToken token)
    {
        if (curve.Target is not null || curve.Property != "LocalMatrix" || curve.MatrixTrack is not { } track ||
            curve.Node < 0 || curve.Node >= _cameraFacing.Length || !_cameraFacing[curve.Node])
        {
            return values;
        }

        var rest = _document.Nodes[curve.Node].LocalTransform;
        if (!SceneBillboardAnimationAdmission.PreservesBasis(track, rest, token))
        {
            return values;
        }

        var cubic = interpolation == SceneInterpolation.CubicSpline;
        var stride = cubic ? 48 : 16;
        if (values.Count % stride != 0)
        {
            return values;
        }

        float[] lanes =
        [
            rest.M11, rest.M12, rest.M13, rest.M14, rest.M21, rest.M22, rest.M23, rest.M24,
            rest.M31, rest.M32, rest.M33, rest.M34, rest.M41, rest.M42, rest.M43, rest.M44
        ];
        float[]? pinned = null;
        for (var key = 0; key < values.Count / stride; key++)
        {
            token.ThrowIfCancellationRequested();
            for (var component = 0; component < 16; component++)
            {
                if (component is 12 or 13 or 14)
                {
                    continue;
                }

                Set(key * stride + (cubic ? 16 : 0) + component, lanes[component]);
                if (!cubic)
                {
                    continue;
                }

                Set(key * stride + component, 0f);
                Set(key * stride + 32 + component, 0f);
            }
        }

        return pinned ?? values;

        // <summary>Lazily copies the lowered curve and replaces one lane when its Float32 bits differ from the required rest value.</summary>
        // <param name="position">The value or derivative lane index selected by the surrounding key traversal.</param>
        // <param name="value">The rest-matrix lane or zero derivative to pin exactly, including its signed-zero bits.</param>
        void Set(int position, float value)
        {
            if (BitConverter.SingleToInt32Bits(values[position]) == BitConverter.SingleToInt32Bits(value))
            {
                return;
            }

            pinned ??= values.ToArray();
            pinned[position] = value;
        }
    }

    /// <summary>
    ///     The constrained camera-facing nodes whose inherited basis a clip changes in a way the source may compose
    ///     differently with its facing.
    /// </summary>
    /// <param name="clip">An admitted source clip.</param>
    /// <param name="token">Cancels the curve scans and the ancestry walks.</param>
    /// <returns>
    ///     One effect per camera-facing node for which the importer may build a facing constraint
    ///     (<see cref="BlendBillboardConstraints.EmitsConstraint" />) and which the clip reaches with rotation (on the node or
    ///     an
    ///     ancestor) or with a non-uniform scale on a strict ancestor; empty when there is none.
    /// </returns>
    /// <remarks>
    ///     Value-based: a rotation or Euler track held at the rest rotation, a matrix whose keys keep the rest basis, a
    ///     translation-only post-transform, and a component-equal scale change nothing here. A node's own non-uniform scale is
    ///     not reported: it scales the card along the node's own axes, which a replacing constraint keeps as per-axis
    ///     magnitudes,
    ///     and it cannot move the node-space image of a document lock axis off its axis.
    /// </remarks>
    internal IReadOnlyList<BlendCameraFacingAnimationEffect> Effects(SceneAnimation clip, CancellationToken token)
    {
        if (_worlds.Length == 0)
        {
            return [];
        }

        var rotated = new bool[_cameraFacing.Length];
        var nonUniform = new bool[_cameraFacing.Length];
        var any = false;
        foreach (var curve in BlendAnimationCurves.Enumerate(clip))
        {
            token.ThrowIfCancellationRequested();
            if (curve.State == SceneAnimationChannelState.NotDriven || curve.Target is not null)
            {
                continue;
            }

            switch (curve.Property)
            {
                case "Rotation" when !RotationHeldAtRest(curve, token):
                case "LocalMatrix" or "PostTransform" when ChangesBasis(curve, token):
                    rotated[curve.Node] = any = true;
                    break;
                case "Scale" when !IsUniformScale(curve, token):
                    nonUniform[curve.Node] = any = true;
                    break;
            }
        }

        foreach (var track in clip.EulerRotationTracks)
        {
            token.ThrowIfCancellationRequested();
            if (!EulerHeldAtRest(track, token))
            {
                rotated[track.NodeIndex] = any = true;
            }
        }

        if (!any)
        {
            return [];
        }

        var result = new List<BlendCameraFacingAnimationEffect>();
        for (var node = 0; node < _cameraFacing.Length; node++)
        {
            token.ThrowIfCancellationRequested();
            if (!_cameraFacing[node] ||
                !BlendBillboardConstraints.EmitsConstraint(_document.Nodes[node], _worlds[node]))
            {
                continue;
            }

            var rotatedNode = -1;
            var scaledAncestor = -1;
            for (var chain = node; chain >= 0; chain = _parents[chain])
            {
                token.ThrowIfCancellationRequested();
                if (rotatedNode < 0 && rotated[chain])
                {
                    rotatedNode = chain;
                }

                if (scaledAncestor < 0 && chain != node && nonUniform[chain])
                {
                    scaledAncestor = chain;
                }
            }

            if (rotatedNode >= 0 || scaledAncestor >= 0)
            {
                result.Add(new BlendCameraFacingAnimationEffect(node, rotatedNode, scaledAncestor));
            }
        }

        return result.AsReadOnly();
    }

    /// <summary>Whether a transform curve can change its node's linear basis.</summary>
    /// <param name="curve">A driven matrix or post-transform curve.</param>
    /// <param name="token">Cancels the matrix-key comparison.</param>
    /// <returns>
    ///     False for a matrix track whose every key keeps the rest basis (Core's shared test) and for a post-transform
    ///     that only translates; true otherwise.
    /// </returns>
    private bool ChangesBasis(BlendAnimationCurve curve, CancellationToken token)
    {
        return curve.Property switch
        {
            "LocalMatrix" => curve.MatrixTrack is not { } track ||
                             !SceneBillboardAnimationAdmission.PreservesBasis(track,
                                 _document.Nodes[curve.Node].LocalTransform, token),
            "PostTransform" => curve.StaticValue is not { Count: 16 } lanes ||
                               !SceneBillboardAnimationAdmission.IsTranslation(new Matrix4x4(
                                   lanes[0], lanes[1], lanes[2], lanes[3], lanes[4], lanes[5], lanes[6], lanes[7],
                                   lanes[8], lanes[9], lanes[10], lanes[11], lanes[12], lanes[13], lanes[14],
                                   lanes[15])),
            _ => true
        };
    }

    /// <summary>
    ///     Whether a quaternion curve holds the node's authored rest rotation (or its negation, the same rotation) for
    ///     all time.
    /// </summary>
    /// <param name="curve">A driven rotation curve on a node with authored TRS.</param>
    /// <param name="token">Cancels the key scan.</param>
    /// <returns>True only when every key, control point, tangent and fallback proves it; false for anything else.</returns>
    private bool RotationHeldAtRest(BlendAnimationCurve curve, CancellationToken token)
    {
        if (_document.Nodes[curve.Node].LocalTrs is not { } trs)
        {
            return false;
        }

        var rest = trs.Rotation;
        return Holds(curve.Values, curve.Interpolation, curve.State, curve.StaticValue, curve.Spline,
                   [rest.X, rest.Y, rest.Z, rest.W], token) ||
               Holds(curve.Values, curve.Interpolation, curve.State, curve.StaticValue, curve.Spline,
                   [-rest.X, -rest.Y, -rest.Z, -rest.W], token);
    }

    /// <summary>Whether an XYZ Euler track holds one rotation that is the node's authored rest rotation.</summary>
    /// <param name="track">A source Euler track.</param>
    /// <param name="token">Cancels the axis scans.</param>
    /// <returns>
    ///     True when no axis is driven, or when every axis holds one value for all time and the composed rotation
    ///     (qZ qY qX, Core's <c>ScenePoseChannel.SampleEulerRotation</c> order, in double) lies within
    ///     <see cref="RestRotationToleranceRadians" /> of the authored rest quaternion; false otherwise, conservatively for an
    ///     undriven axis beside driven ones.
    /// </returns>
    private bool EulerHeldAtRest(SceneEulerRotationTrack track, CancellationToken token)
    {
        SceneCurve[] axes = [track.X, track.Y, track.Z];
        if (axes.All(static axis => axis.State == SceneAnimationChannelState.NotDriven))
        {
            return true;
        }

        if (track.Order != SceneEulerOrder.Xyz || _document.Nodes[track.NodeIndex].LocalTrs is not { } trs)
        {
            return false;
        }

        var halves = new double[3];
        for (var axis = 0; axis < 3; axis++)
        {
            if (HeldValue(axes[axis], token) is not { } value)
            {
                return false;
            }

            halves[axis] = value / 2.0;
        }

        var (x, y, z, w) = Multiply(
            Multiply((0, 0, Math.Sin(halves[2]), Math.Cos(halves[2])),
                (0, Math.Sin(halves[1]), 0, Math.Cos(halves[1]))),
            (Math.Sin(halves[0]), 0, 0, Math.Cos(halves[0])));
        var rest = trs.Rotation;
        var restLength = Math.Sqrt((double)rest.X * rest.X + (double)rest.Y * rest.Y + (double)rest.Z * rest.Z +
                                   (double)rest.W * rest.W);
        if (!(restLength > 0) || !double.IsFinite(restLength))
        {
            return false;
        }

        var (rx, ry, rz, rw) =
            Multiply((-rest.X / restLength, -rest.Y / restLength, -rest.Z / restLength, rest.W / restLength),
                (x, y, z, w));
        var angle = 2 * Math.Atan2(Math.Sqrt(rx * rx + ry * ry + rz * rz), Math.Abs(rw));
        return angle <= RestRotationToleranceRadians;
    }

    /// <summary>The one value a scalar curve takes for all time, or null when that is not proven.</summary>
    /// <param name="axis">A one-component source curve.</param>
    /// <param name="token">Cancels the key scan.</param>
    /// <returns>The held value, or null for an undriven, varying or quantized curve.</returns>
    private static float? HeldValue(SceneCurve axis, CancellationToken token)
    {
        float candidate;
        if (axis.State == SceneAnimationChannelState.NotDriven)
        {
            return null;
        }

        if (axis.State == SceneAnimationChannelState.Constant)
        {
            if (axis.StaticValue is not { Count: 1 } fixedValue)
            {
                return null;
            }

            candidate = fixedValue[0];
        }
        else if (axis.Spline is { } spline)
        {
            if (spline.IsQuantized || spline.ControlPoints.Count == 0)
            {
                return null;
            }

            candidate = spline.ControlPoints[0];
        }
        else
        {
            var tangents = axis.Interpolation is SceneInterpolation.Hermite or SceneInterpolation.CubicSpline;
            if (axis.Values.Count <= (tangents ? 1 : 0))
            {
                return null;
            }

            candidate = axis.Values[tangents ? 1 : 0];
        }

        return Holds(axis.Values, axis.Interpolation, axis.State, axis.StaticValue, axis.Spline, [candidate], token)
            ? candidate
            : null;
    }

    /// <summary>Whether a source curve takes the given value for all time.</summary>
    /// <param name="values">
    ///     Key-major values (Hermite and CUBICSPLINE keys: incoming, value, outgoing; Gamebryo Squad keys:
    ///     incoming inner quaternion, key, outgoing inner quaternion).
    /// </param>
    /// <param name="interpolation">The source policy.</param>
    /// <param name="state">The driven, constant or undriven declaration.</param>
    /// <param name="staticValue">The constant value or keyed fallback.</param>
    /// <param name="spline">Source B-spline controls, if any.</param>
    /// <param name="value">The value to hold, one entry per component.</param>
    /// <param name="token">Cancels the scan.</param>
    /// <returns>
    ///     True when every key value (and inner Squad control) equals the value, every source tangent is zero, every
    ///     control point equals it and the fallback, if any, equals it; with all keys equal, TCB, linear, step and B-spline
    ///     policies cannot leave that value.
    /// </returns>
    private static bool Holds(IReadOnlyList<float> values, SceneInterpolation interpolation,
        SceneAnimationChannelState state,
        IReadOnlyList<float>? staticValue, SceneBSplineCurve? spline, float[] value, CancellationToken token)
    {
        var width = value.Length;
        if (state == SceneAnimationChannelState.NotDriven)
        {
            return false;
        }

        if (staticValue is not null && (staticValue.Count != width || !Matches(staticValue, 0, value)))
        {
            return false;
        }

        if (state == SceneAnimationChannelState.Constant)
        {
            return staticValue is not null;
        }

        if (spline is not null)
        {
            if (spline.IsQuantized || spline.ControlPoints.Count == 0 ||
                spline.ControlPoints.Count % width != 0)
            {
                return false;
            }

            for (var offset = 0; offset < spline.ControlPoints.Count; offset += width)
            {
                token.ThrowIfCancellationRequested();
                if (!Matches(spline.ControlPoints, offset, value))
                {
                    return false;
                }
            }

            return true;
        }

        var tangents = interpolation is SceneInterpolation.Hermite or SceneInterpolation.CubicSpline;
        var squad = interpolation == SceneInterpolation.GamebryoSquad;
        var stride = width * (tangents || squad ? 3 : 1);
        if (values.Count == 0 || values.Count % stride != 0)
        {
            return false;
        }

        for (var offset = 0; offset < values.Count; offset += stride)
        {
            token.ThrowIfCancellationRequested();
            if (tangents
                    ? !Zero(values, offset, width) || !Matches(values, offset + width, value) ||
                      !Zero(values, offset + 2 * width, width)
                    : squad
                        ? !Matches(values, offset, value) || !Matches(values, offset + width, value) ||
                          !Matches(values, offset + 2 * width, value)
                        : !Matches(values, offset, value))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Whether a buffer's components at an offset equal the given value (negative zero equals zero).</summary>
    private static bool Matches(IReadOnlyList<float> values, int offset, float[] value)
    {
        for (var component = 0; component < value.Length; component++)
        {
            if (values[offset + component] != value[component])
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Whether a buffer's components at an offset are all zero.</summary>
    private static bool Zero(IReadOnlyList<float> values, int offset, int width)
    {
        for (var component = 0; component < width; component++)
        {
            if (values[offset + component] != 0)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>The Hamilton product of two XYZW quaternions in double.</summary>
    private static (double X, double Y, double Z, double W) Multiply((double X, double Y, double Z, double W) a,
        (double X, double Y, double Z, double W) b)
    {
        return (a.W * b.X + a.X * b.W + a.Y * b.Z - a.Z * b.Y,
            a.W * b.Y - a.X * b.Z + a.Y * b.W + a.Z * b.X,
            a.W * b.Z + a.X * b.Y - a.Y * b.X + a.Z * b.W,
            a.W * b.W - a.X * b.X - a.Y * b.Y - a.Z * b.Z);
    }

    /// <summary>
    ///     Whether every source scale vector (keys, source tangents, the fallback and any spline controls) has three
    ///     equal components.
    /// </summary>
    /// <param name="curve">A driven scale curve.</param>
    /// <param name="token">Cancels the scan.</param>
    /// <returns>
    ///     True when the source is component-equal; every lowering step applies identical arithmetic to each
    ///     component, so the packaged buffers are then component-equal too.
    /// </returns>
    private static bool IsUniformScale(BlendAnimationCurve curve, CancellationToken token)
    {
        if (!Uniform(curve.Values, token) || (curve.StaticValue is { } fallback && !Uniform(fallback, token)))
        {
            return false;
        }

        if (curve.TransformTrack?.GrannyCurve is { } granny)
        {
            return Uniform(granny.ControlPoints, token);
        }

        if (curve.Spline is not { } spline)
        {
            return true;
        }

        if (!spline.IsQuantized)
        {
            return Uniform(spline.ControlPoints, token);
        }

        var quantized = spline.QuantizedControlPoints;
        if (quantized.Count % 3 != 0)
        {
            return false;
        }

        for (var offset = 0; offset < quantized.Count; offset += 3)
        {
            if ((offset & 4095) == 0)
            {
                token.ThrowIfCancellationRequested();
            }

            if (quantized[offset] != quantized[offset + 1] || quantized[offset] != quantized[offset + 2])
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Whether a buffer of three-component vectors holds only component-equal vectors.</summary>
    /// <param name="values">Vector-major Float32 components.</param>
    /// <param name="token">Cancels the scan.</param>
    /// <returns>False for a buffer that is not a whole number of vectors.</returns>
    private static bool Uniform(IReadOnlyList<float> values, CancellationToken token)
    {
        if (values.Count % 3 != 0)
        {
            return false;
        }

        for (var offset = 0; offset < values.Count; offset += 3)
        {
            if ((offset & 4095) == 0)
            {
                token.ThrowIfCancellationRequested();
            }

            if (values[offset] != values[offset + 1] || values[offset] != values[offset + 2])
            {
                return false;
            }
        }

        return true;
    }
}
