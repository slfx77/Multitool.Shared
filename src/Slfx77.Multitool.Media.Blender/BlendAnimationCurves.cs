// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Enumerates independent native numeric channels without merging timelines or changing source buffers.</summary>
internal static class BlendAnimationCurves
{
    /// <summary>Returns native numeric buffers, deriving source tangents once through the common conversion implementation.</summary>
    /// <param name="curve">The admitted numeric source channel.</param>
    /// <param name="token">Cancels source tangent conversion before returning any derived buffers.</param>
    /// <param name="preparation">Optional plan-owned reuse of completed typed SRT buffers.</param>
    /// <returns>
    ///     Borrowed ordinary buffers or privately owned derived derivatives, with their native policy; the same buffers
    ///     as <see cref="LowerNative" />, without its evidence.
    /// </returns>
    internal static (IReadOnlyList<float> Times, IReadOnlyList<float> Values, SceneInterpolation Interpolation,
        IReadOnlyList<SceneInterpolation>? SegmentInterpolations)
        Lower(BlendAnimationCurve curve, CancellationToken token, BlendGrannySrtPreparation? preparation = null)
    {
        var native = LowerNative(curve, token, preparation);
        return (native.Times, native.Values, native.Interpolation, native.SegmentInterpolations);
    }

    /// <summary>
    ///     Lowers a channel to the exact buffers admission validates and the package mapper writes, with the evidence of
    ///     every cubic handle ordinate written as a zero derivative.
    /// </summary>
    /// <param name="curve">The admitted numeric source channel.</param>
    /// <param name="token">Cancels source conversion, clock retiming, bridging, sign continuity and ordinate flattening.</param>
    /// <param name="preparation">Optional bounded owner shared by admission and package construction.</param>
    /// <returns>
    ///     The native buffers of <see cref="LowerBridged" />; for the channels
    ///     <see cref="BlendAnimationQuaternionSigns.Applies" /> selects, key signs kept continuous
    ///     (<see cref="BlendAnimationQuaternionSigns.Continue" />); then <see cref="BlendAnimationNativeOrdinates" /> applied
    ///     once, with
    ///     the flattening evidence (empty when no ordinate was erased and the value buffer is returned unchanged). Negating
    ///     keys does
    ///     not change which ordinates erase: Float32 rounding to nearest is symmetric.
    /// </returns>
    internal static (IReadOnlyList<float> Times, IReadOnlyList<float> Values, SceneInterpolation Interpolation,
        IReadOnlyList<SceneInterpolation>? SegmentInterpolations, BlendNativeOrdinateEvidence Ordinates)
        LowerNative(BlendAnimationCurve curve, CancellationToken token, BlendGrannySrtPreparation? preparation = null)
    {
        if (curve.MatrixTrack?.Granny2Srt is not null)
        {
            var candidate = (preparation?.GetGranny2(curve, token) ??
                             BlendGranny2AnimationPreparation.Prepare(curve, cancellationToken: token)).Destination;
            return (candidate.Times, candidate.Values, SceneInterpolation.Linear, candidate.SegmentInterpolations,
                default);
        }

        if (curve.MatrixTrack?.GrannySrt is not null)
        {
            var certified = preparation?.Get(curve, token) ??
                            BlendGrannySrtDestinationCertificate.Analyze(curve, token);
            return (certified.Times, certified.Values, SceneInterpolation.Linear, certified.SegmentInterpolations,
                default);
        }

        var lowered = LowerBridged(curve, token);
        var values = BlendAnimationQuaternionSigns.Applies(curve)
            ? BlendAnimationQuaternionSigns.Continue(lowered.Times, lowered.Values, lowered.Interpolation,
                lowered.SegmentInterpolations, token)
            : lowered.Values;
        var flattened = BlendAnimationNativeOrdinates.Flatten(lowered.Times, values, curve.Width, lowered.Interpolation,
            lowered.SegmentInterpolations, token);
        return (lowered.Times, flattened.Values, lowered.Interpolation, lowered.SegmentInterpolations,
            flattened.Evidence);
    }

    /// <summary>
    ///     Returns the clock-retimed or source-lowered buffers with cubic spans too narrow for a native handle made
    ///     LINEAR, before quaternion sign continuity and ordinate flattening.
    /// </summary>
    /// <param name="curve">The admitted numeric source channel.</param>
    /// <param name="token">Cancels source tangent conversion before returning any derived buffers.</param>
    /// <returns>Borrowed ordinary buffers or privately owned derived derivatives, with their native policy.</returns>
    internal static (IReadOnlyList<float> Times, IReadOnlyList<float> Values, SceneInterpolation Interpolation,
        IReadOnlyList<SceneInterpolation>? SegmentInterpolations)
        LowerBridged(BlendAnimationCurve curve, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        IReadOnlyList<float> times, values;
        SceneInterpolation interpolation;
        IReadOnlyList<SceneInterpolation>? segments;
        if (BlendAnimationClockCurves.HasClock(curve) && curve.State == SceneAnimationChannelState.Keyed)
        {
            var retimed = BlendAnimationClockCurves.Lower(curve, token);
            times = retimed.Times;
            values = retimed.Values;
            interpolation = retimed.Interpolation;
            segments = retimed.SegmentInterpolations;
        }
        else
        {
            var source = LowerSource(curve, token);
            times = source.Times;
            values = source.Values;
            interpolation = source.Interpolation;
            segments = source.SegmentInterpolations;
        }

        var bridged = BlendAnimationCubicBridges.Bridge(times, interpolation, segments, token);
        return (times, values, interpolation, bridged);
    }

    /// <summary>Converts interpolation in the original signed source-time domain before any clock retiming.</summary>
    internal static (IReadOnlyList<float> Times, IReadOnlyList<float> Values, SceneInterpolation Interpolation,
        IReadOnlyList<SceneInterpolation>? SegmentInterpolations) LowerSource(BlendAnimationCurve curve,
            CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (curve.Spline is not null)
        {
            return LowerSpline(curve, token);
        }

        if (curve.TransformTrack?.GrannyCurve is not null)
        {
            var lowered = BlendAnimationGrannyCurves.Source(curve, token);
            return (lowered.Times, lowered.Values, lowered.Interpolation, lowered.SegmentInterpolations);
        }

        if (curve.MatrixTrack is { } matrix)
        {
            if (matrix.GrannySrt is not null)
            {
                var source = BlendAnimationGrannySrtCurves.Source(curve, token);
                return (source.Times, source.Values, SceneInterpolation.Linear,
                    BlendAnimationGrannySrtCurves.Segments(source, token));
            }

            var lowered = SceneMatrixComponentConversion.Lower(matrix, curve.PlaybackDurationSeconds, token);
            return (lowered.Times, lowered.Values, lowered.Interpolation, lowered.SegmentInterpolations);
        }

        if (curve.Property == "Rotation")
        {
            if (BlendAnimationGamebryoSquadCurves.IsSquad(curve))
            {
                return BlendAnimationGamebryoSquadCurves.Lower(curve, token);
            }

            if (BlendAnimationGamebryoCurves.IsGamebryo(curve))
            {
                return BlendAnimationGamebryoCurves.Lower(curve, token);
            }

            if (BlendAnimationQuaternionCurves.IsPolynomial(curve))
            {
                return BlendAnimationQuaternionCurves.Lower(curve, token);
            }

            var rotation = SceneQuaternionComponentConversion.Lower(
                curve.State == SceneAnimationChannelState.Constant ? [0] : curve.Times,
                curve.State == SceneAnimationChannelState.Constant ? curve.StaticValue! : curve.Values,
                curve.State == SceneAnimationChannelState.Constant ? SceneInterpolation.Step : curve.Interpolation,
                token);
            return (rotation.Times, rotation.Values, rotation.Interpolation, null);
        }

        if (curve.State == SceneAnimationChannelState.Constant)
        {
            return ([0], curve.StaticValue!, SceneInterpolation.Step, null);
        }

        if (curve.Interpolation is not (SceneInterpolation.Hermite or SceneInterpolation.Tbc))
        {
            return (curve.Times, curve.Values, curve.Interpolation, null);
        }

        var derived = SceneSourceCurveConversion.Lower(curve.Times, curve.Values, curve.Width,
            curve.Interpolation, curve.TbcParameters, curve.TbcEndpoints, token);
        return (curve.Times, derived.Values, derived.Interpolation, null);
    }

    /// <summary>Yields source-ordered channel views; independent Euler axes and morph targets retain their own grids.</summary>
    /// <param name="clip">The immutable source clip.</param>
    /// <returns>Borrowed curve views, including undriven declarations for metadata.</returns>
    internal static IEnumerable<BlendAnimationCurve> Enumerate(SceneAnimation clip)
    {
        var duration = BlendAnimationAdmission.Duration(clip);
        foreach (var curve in EnumerateSource(clip, duration))
        {
            yield return curve;
        }
    }

    /// <summary>Enumerates original declarations without deriving a playback extent or evaluating unsupported clocks.</summary>
    /// <param name="clip">The unchanged original clip, including metadata-only or unadmitted playback.</param>
    /// <returns>Source views whose unused playback extent is zero; these are for source metadata only.</returns>
    internal static IEnumerable<BlendAnimationCurve> EnumerateMetadata(SceneAnimation clip)
    {
        return EnumerateSource(clip, 0);
    }

    /// <summary>Shares original channel ordering while keeping executable duration derivation outside metadata traversal.</summary>
    private static IEnumerable<BlendAnimationCurve> EnumerateSource(SceneAnimation clip, float duration)
    {
        for (var i = 0; i < clip.TransformTracks.Count; i++)
        {
            var track = clip.TransformTracks[i];
            yield return new BlendAnimationCurve("transform-tracks", i, track.NodeIndex, track.Property.ToString(), 0,
                track.Property == SceneTransformProperty.Rotation ? 4 : 3, track.Times, track.Values,
                track.Interpolation, track.State, track.StaticValue, track.TbcParameters, track.TbcEndpoints,
                track.SourcePolicy,
                Spline: track.Spline, TransformTrack: track, PlaybackDurationSeconds: duration,
                ClipClock: clip.Clock, TrackClock: track.Clock);
        }

        for (var i = 0; i < clip.EulerRotationTracks.Count; i++)
        {
            var track = clip.EulerRotationTracks[i];
            yield return Numeric("euler-rotation-tracks", i, track.NodeIndex, "EulerRotation", 0, track.X,
                track.SourcePolicy, clip, duration, track.Clock);
            yield return Numeric("euler-rotation-tracks", i, track.NodeIndex, "EulerRotation", 1, track.Y,
                track.SourcePolicy, clip, duration, track.Clock);
            yield return Numeric("euler-rotation-tracks", i, track.NodeIndex, "EulerRotation", 2, track.Z,
                track.SourcePolicy, clip, duration, track.Clock);
        }

        for (var i = 0; i < clip.MorphTracks.Count; i++)
        {
            var track = clip.MorphTracks[i];
            yield return new BlendAnimationCurve("morph-tracks", i, track.NodeIndex, "MorphWeights", 0,
                track.TargetCount,
                track.Times, track.Weights, track.Interpolation, SceneAnimationChannelState.Keyed, null,
                track.TbcParameters, track.TbcEndpoints, track.SourcePolicy,
                PlaybackDurationSeconds: duration, ClipClock: clip.Clock, TrackClock: track.Clock);
        }

        for (var i = 0; i < clip.MorphTargetTracks.Count; i++)
        {
            var track = clip.MorphTargetTracks[i];
            yield return Numeric("morph-target-tracks", i, track.NodeIndex, "MorphWeights", track.TargetIndex,
                track.Weight, track.SourcePolicy, clip, duration, track.Clock);
        }

        for (var i = 0; i < clip.MatrixTracks.Count; i++)
        {
            var track = clip.MatrixTracks[i];
            yield return new BlendAnimationCurve("matrix-tracks", i, track.NodeIndex, "LocalMatrix", 0, 16,
                track.Times, [], SceneInterpolation.Linear, SceneAnimationChannelState.Keyed, null,
                null, null, track.SourcePolicy, track, duration, ClipClock: clip.Clock, TrackClock: track.Clock,
                SourceAnimation: clip);
        }

        for (var i = 0; i < clip.TransformBases.Count; i++)
        {
            var basis = clip.TransformBases[i];
            yield return new BlendAnimationCurve("transform-bases", i, basis.NodeIndex, "PostTransform", 0, 16,
                [], [], SceneInterpolation.Step, SceneAnimationChannelState.Constant,
                Components(basis.PostTransform), null, null, null);
        }

        for (var i = 0; i < clip.PropertyTracks.Count; i++)
        {
            var track = clip.PropertyTracks[i];
            var target = track.Target;
            var node = target.Kind == ScenePropertyKind.NodeVisibility ? target.Index : -1;
            yield return Numeric("property-tracks", i, node, target.Kind.ToString(), 0,
                track.Curve, track.SourcePolicy, clip, duration, track.Clock, target);
        }
    }

    /// <summary>Retains row-vector matrix components in the package's canonical row-major order.</summary>
    private static float[] Components(Matrix4x4 value)
    {
        return
        [
            value.M11, value.M12, value.M13, value.M14, value.M21, value.M22, value.M23, value.M24,
            value.M31, value.M32, value.M33, value.M34, value.M41, value.M42, value.M43, value.M44
        ];
    }

    /// <summary>Retains an independent axis, morph or typed property curve without merging its timeline or target identity.</summary>
    private static BlendAnimationCurve Numeric(string domain, int index, int node, string property, int component,
        SceneCurve curve, SceneAnimationTrackSourcePolicy? policy, SceneAnimation clip, float duration,
        SceneAnimationClock? clock,
        ScenePropertyTarget? target = null)
    {
        return new BlendAnimationCurve(domain, index, node, property, component, curve.ComponentCount, curve.Times,
            curve.Values,
            curve.Interpolation, curve.State, curve.StaticValue, curve.TbcParameters, curve.TbcEndpoints, policy,
            Spline: curve.Spline, PlaybackDurationSeconds: duration,
            ClipClock: clip.Clock, TrackClock: clock, Target: target);
    }

    /// <summary>
    ///     Uses the common analytic spline converter, preserving raw quaternion controls before destination
    ///     normalization.
    /// </summary>
    private static (IReadOnlyList<float> Times, IReadOnlyList<float> Values, SceneInterpolation Interpolation,
        IReadOnlyList<SceneInterpolation>? SegmentInterpolations) LowerSpline(BlendAnimationCurve curve,
            CancellationToken token)
    {
        var spline = curve.Spline!;
        var analysis = SceneBSplineComponentConversion.Analyze(spline, token);
        var numericBytes = (long)analysis.KeyCount * (1 + curve.Width * (spline.Degree >= 2 ? 3 : 1)) * sizeof(float);
        var nativeBytes = (long)analysis.KeyCount * curve.Width * 80;
        if (analysis.KeyCount > 1_048_576 || numericBytes + nativeBytes > 128L * 1024 * 1024)
        {
            throw new NotSupportedException("A Blender spline exceeds the bounded numeric/native key allowance.");
        }

        if (curve.Property == "Rotation")
        {
            var rotation = SceneQuaternionBSplineAdmission.Analyze(spline, analysis.Error, token);
            if (Math.BitDecrement(rotation.MinimumNorm - analysis.Error) < .125 ||
                Math.BitIncrement(rotation.MaximumNorm + analysis.Error) > 8)
            {
                throw new NotSupportedException(
                    "A Blender quaternion spline exceeds the native raw-component amplitude domain [1/8,8].");
            }
        }
        else if (Math.BitIncrement(analysis.Error / analysis.Magnitude) > 0.000001)
        {
            throw new NotSupportedException(
                "A Blender numeric spline exceeds the normalized component storage-error bound of 1e-6.");
        }

        var lowered = SceneBSplineComponentConversion.Lower(spline, token);
        return (lowered.Times, lowered.Values, lowered.Interpolation, null);
    }
}
