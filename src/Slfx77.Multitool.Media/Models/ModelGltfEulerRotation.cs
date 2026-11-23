// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Converts independent XYZ scalar axes to continuously certified glTF quaternion keys.</summary>
/// <remarks>
///     Adaptive polynomial subdivision retains complete angle windings. Acceptance combines a
///     quaternion curvature theorem, the existing quaternion chord/slerp certificate, source arithmetic and
///     rounded key-time displacement. STEP discontinuities retain their exact source knots; mixed varying
///     STEP and continuous axes are refused because one glTF sampler cannot express both policies.
/// </remarks>
internal static class ModelGltfEulerRotation
{
    /// <summary>The output and clock-expansion key cap shared with existing adaptive quaternion conversion.</summary>
    internal const int MaximumKeys = ModelGltfQuaternionSpline.MaximumKeys;

    private const int MaximumDepth = 32;
    private const int MaximumCertificateNodes = 4_194_304;
    private static readonly double AllowedRadians = Math.BitDecrement(Math.BitDecrement(Math.PI) / 3600);

    /// <summary>
    ///     Counts continuously certified output keys while retaining only bounded numeric preparation and recursion
    ///     scratch.
    /// </summary>
    /// <param name="track">The immutable XYZ axes and source identity; clocks are applied in a subsequent shared stage.</param>
    /// <param name="token">Cancels numeric preparation, every certificate node and counting.</param>
    /// <returns>The admitted key count and at most 0.05-degree source-time error, or a concrete refusal.</returns>
    internal static ModelGltfQuaternionSplineAnalysis Analyze(SceneEulerRotationTrack track, CancellationToken token)
    {
        try
        {
            var prepared = ModelGltfEulerPreparation.Create(track, token);
            var output = Traverse(prepared, null, null, token);
            return new ModelGltfQuaternionSplineAnalysis(true, output.Count, output.MaximumErrorRadians, null);
        }
        catch (NotSupportedException exception)
        {
            return new ModelGltfQuaternionSplineAnalysis(false, 0, 0, exception.Message);
        }
        catch (ArithmeticException exception)
        {
            return new ModelGltfQuaternionSplineAnalysis(false, 0, 0, exception.Message);
        }
        catch (InvalidDataException exception)
        {
            return new ModelGltfQuaternionSplineAnalysis(false, 0, 0, exception.Message);
        }
    }

    /// <summary>Emits exactly the keys admitted by the same deterministic continuous traversal.</summary>
    /// <param name="track">The unchanged source axes, retaining signed source domains and complete windings.</param>
    /// <param name="token">Cancels before allocation and during unpublished output construction.</param>
    /// <returns>STEP for held/step axes, otherwise LINEAR quaternion keys, in preclock source time.</returns>
    /// <exception cref="NotSupportedException">Precision, representation or bounded-work admission fails.</exception>
    internal static (SceneInterpolation Interpolation, float[] Times, float[] Values) Emit(
        SceneEulerRotationTrack track, CancellationToken token)
    {
        var prepared = ModelGltfEulerPreparation.Create(track, token);
        var analysis = Traverse(prepared, null, null, token);
        token.ThrowIfCancellationRequested();
        var times = new float[analysis.Count];
        var values = new float[checked(analysis.Count * 4)];
        var emitted = Traverse(prepared, times, values, token);
        if (analysis.Count != emitted.Count)
        {
            throw new InvalidDataException("Euler admission and emission produced different output key counts.");
        }

        return (
            prepared.Curve.Interpolation == SceneInterpolation.Step
                ? SceneInterpolation.Step
                : SceneInterpolation.Linear,
            times, values);
    }

    /// <summary>Shares complete source-error admission, global-speed proof and key traversal between analysis and emission.</summary>
    /// <param name="prepared">Bounded numeric preparation and its separate source-error allowance.</param>
    /// <param name="times">Optional exactly sized output times.</param>
    /// <param name="values">Optional exactly sized XYZW values.</param>
    /// <param name="token">Cancels every interval and output key.</param>
    /// <returns>The common counting/emission sink and maximum continuous angular certificate.</returns>
    private static ModelGltfQuaternionSplineOutput Traverse(ModelGltfEulerPreparation prepared, float[]? times,
        float[]? values, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!double.IsFinite(prepared.SourceErrorRadians) || prepared.SourceErrorRadians >= AllowedRadians)
        {
            throw new NotSupportedException(
                "Euler source conversion and runtime arithmetic exhaust the 0.05-degree stage allowance.");
        }

        var output = new ModelGltfQuaternionSplineOutput(times, values);
        var curve = prepared.Curve;
        if (curve.Interpolation == SceneInterpolation.Step)
        {
            for (var key = 0; key < curve.Times.Count; key++)
            {
                token.ThrowIfCancellationRequested();
                output.Add(curve.Times[key],
                    ModelGltfEulerMath.Held(curve.Values[key * 3], curve.Values[key * 3 + 1],
                        curve.Values[key * 3 + 2]));
            }

            output.MaximumErrorRadians = prepared.SourceErrorRadians;
            return output;
        }

        Span<Bound> controls = stackalloc Bound[12];
        Span<Bound> quaternion = stackalloc Bound[4];
        var maximumSpeed = 0d;
        for (var span = 0; span + 1 < curve.Times.Count; span++)
        {
            token.ThrowIfCancellationRequested();
            prepared.ReadControls(span, controls);
            maximumSpeed = Math.Max(maximumSpeed, ModelGltfEulerMath.Speed(controls,
                Bound.Exact(curve.Times[span + 1]) - Bound.Exact(curve.Times[span])));
        }

        if (!double.IsFinite(maximumSpeed))
        {
            throw new NotSupportedException("Euler rotation has no finite source angular-speed bound.");
        }

        var certificateNodes = 0;
        for (var span = 0; span + 1 < curve.Times.Count; span++)
        {
            token.ThrowIfCancellationRequested();
            prepared.ReadControls(span, controls);
            if (span == 0)
            {
                ModelGltfEulerMath.Quaternion(controls[..3], quaternion);
                output.Add(curve.Times[0], ModelGltfQuaternionSpline.RoundQuaternion(quaternion));
            }

            EmitSpan(controls, Bound.Exact(curve.Times[span]), Bound.Exact(curve.Times[span + 1]),
                maximumSpeed, prepared.SourceErrorRadians, 0, output, ref certificateNodes, token);
        }

        return output;
    }

    /// <summary>Accepts a continuous curvature/slerp certificate or subdivides all three exact axis polynomials together.</summary>
    /// <param name="controls">Four XYZ Bernstein controls for the current local parameter domain.</param>
    /// <param name="start">The unrounded source start enclosure.</param>
    /// <param name="stop">The unrounded source stop enclosure.</param>
    /// <param name="maximumSpeed">Global radians-per-second speed, including neighboring spans and endpoint holds.</param>
    /// <param name="sourceError">Global source conversion/arithmetic radius, never reduced by subdivision.</param>
    /// <param name="depth">The current bounded subdivision depth.</param>
    /// <param name="output">The shared counting or emission destination.</param>
    /// <param name="certificateNodes">Aggregate bounded proof work.</param>
    /// <param name="token">Cancels each proof node before any output publication.</param>
    private static void EmitSpan(ReadOnlySpan<Bound> controls, Bound start, Bound stop, double maximumSpeed,
        double sourceError, int depth, ModelGltfQuaternionSplineOutput output, ref int certificateNodes,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (++certificateNodes > MaximumCertificateNodes)
        {
            throw new NotSupportedException("Euler certification exceeds 4,194,304 analytic subdivision nodes.");
        }

        var roundedStop = (float)stop.Center();
        if (!(roundedStop > output.LastTime))
        {
            throw new NotSupportedException("Euler subdivision collapses distinct source times to one Float32 key.");
        }

        Span<Bound> chord = stackalloc Bound[16];
        ModelGltfEulerMath.Quaternion(controls[..3], chord[..4]);
        ModelGltfEulerMath.Quaternion(controls.Slice(9, 3), chord.Slice(12, 4));
        for (var component = 0; component < 4; component++)
        {
            chord[4 + component] = (Bound.Exact(2) * chord[component] + chord[12 + component]) / Bound.Exact(3);
            chord[8 + component] = (chord[component] + Bound.Exact(2) * chord[12 + component]) / Bound.Exact(3);
        }

        var endpoint = ModelGltfQuaternionSpline.RoundQuaternion(chord.Slice(12, 4));
        var curvature = ModelGltfEulerMath.CurvatureError(controls);
        var geometry = ModelGltfQuaternionSpline.GeometryError(chord, output.LastValue, endpoint, 1e-12);
        var displacement = Math.Max((Bound.Exact(output.LastTime) - start).Magnitude(),
            (Bound.Exact(roundedStop) - stop).Magnitude());
        var total = Bound.Exact(sourceError) + Bound.Exact(curvature) + Bound.Exact(geometry) +
                    Bound.Exact(maximumSpeed) * Bound.Exact(displacement);
        if (double.IsFinite(total.High) && total.High <= AllowedRadians)
        {
            output.MaximumErrorRadians = Math.Max(output.MaximumErrorRadians, total.High);
            output.Add(roundedStop, endpoint);
            return;
        }

        if (depth >= MaximumDepth)
        {
            throw new NotSupportedException("Euler conversion cannot certify 0.05 degrees within 32 subdivisions.");
        }

        Span<Bound> left = stackalloc Bound[12];
        Span<Bound> right = stackalloc Bound[12];
        ModelGltfEulerMath.Split(controls, left, right);
        var middle = (start + stop) / Bound.Exact(2);
        EmitSpan(left, start, middle, maximumSpeed, sourceError, depth + 1, output, ref certificateNodes, token);
        EmitSpan(right, middle, stop, maximumSpeed, sourceError, depth + 1, output, ref certificateNodes, token);
    }
}
