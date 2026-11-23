// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Text.Json.Nodes;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Lowers source B-splines through analytic spans with explicit continuous precision bounds.</summary>
internal static class ModelGltfBSpline
{
    /// <summary>Admits derived curves before allocation, retaining source-indexed precision or failure evidence.</summary>
    internal static ModelFidelityRow Plan(SceneTransformTrack track, int clipIndex, int trackIndex,
        double outputFactor, ModelGltfSplineBudget splineBudget, List<string> limitations, CancellationToken token)
    {
        var target = new SceneElementRef(SceneElementKind.Animation, clipIndex);
        var feature = "animation/transform-tracks/" + trackIndex.ToString(CultureInfo.InvariantCulture) + "/spline";
        try
        {
            var curve = track.Spline!;
            double error;
            int keyCount;
            ModelFidelityBounds bounds;
            string handling;
            if (track.Property == SceneTransformProperty.Rotation)
            {
                var analysis = ModelGltfQuaternionSpline.Analyze(curve, token);
                if (!analysis.IsSupported)
                {
                    throw new NotSupportedException(analysis.Reason ??
                                                    "Spline rotation conversion has no supported continuous error bound.");
                }

                error = analysis.MaximumErrorDegrees;
                keyCount = analysis.KeyCount;
                bounds = new ModelFidelityBounds("normalized spline rotation", "degrees", 0.1, error);
                handling =
                    "Component-normalized source rotations become bounded adaptive spherical keys (STEP for degree zero). No source control is normalized or replaced.";
            }
            else
            {
                var analysis = AnalyzeNumeric(curve, token);
                keyCount = analysis.KeyCount;
                var translation = track.Property == SceneTransformProperty.Translation;
                error = translation
                    ? UpperProduct(analysis.Error, outputFactor)
                    : UpperQuotient(analysis.Error, analysis.Magnitude);
                bounds = translation
                    ? new ModelFidelityBounds("local spline translation after output-unit scale", "meters", 0.0005,
                        error)
                    : new ModelFidelityBounds(
                        "local spline scale components / max(1, largest absolute analytic Bezier control component)",
                        "ratio", 0.000001, error);
                handling =
                    "Analytic knot spans become STEP, LINEAR or CUBICSPLINE keys. The continuous Bernstein bound includes value/derivative precision and rational-knot time displacement. The local-component bound excludes amplification by parent transforms or geometry.";
            }

            if (!bounds.IsWithinLimit)
            {
                throw new NotSupportedException(
                    "Spline conversion exceeds its declared local-component precision bound.");
            }

            splineBudget.Reserve(keyCount);
#pragma warning disable S1244 // Exact zero distinguishes algebraically unchanged output from a declared nonzero precision bound.
            return new ModelFidelityRow(target, feature,
                error == 0 ? ModelFidelityOutcome.Converted : ModelFidelityOutcome.Approximated,
                "animation.bspline-converted",
                handling +
                " Only the bounded source descriptor remains in GLB metadata; exact controls remain in the source document and exact dump.",
                bounds);
#pragma warning restore S1244
        }
        catch (Exception exception) when (exception is NotSupportedException or ArithmeticException
                                              or InvalidDataException)
        {
            limitations.Add(exception.Message);
            return new ModelFidelityRow(target, feature, ModelFidelityOutcome.Degraded,
                "animation.bspline-unrepresentable", exception.Message);
        }
    }

    /// <summary>Allocates only the admitted derived keys and leaves source controls and their encoding unchanged.</summary>
    internal static SceneTransformTrack Lower(SceneTransformTrack track, CancellationToken token)
    {
        var curve = track.Spline!;
        if (track.Property == SceneTransformProperty.Rotation)
        {
            var result = ModelGltfQuaternionSpline.Emit(curve, token);
            return new SceneTransformTrack(track.NodeIndex, track.Property, result.Times, result.Values,
                result.Interpolation);
        }

        var numeric = LowerNumeric(curve, token);
        return new SceneTransformTrack(track.NodeIndex, track.Property, numeric.Times, numeric.Values,
            numeric.Interpolation);
    }

    /// <summary>Counts numeric keys and bounds their continuous absolute Euclidean error without allocating output buffers.</summary>
    /// <param name="curve">One through four unnormalized numeric components over a finite increasing signed source domain.</param>
    /// <param name="token">Cancels before admission and during the constant-scratch analytic span traversal.</param>
    /// <returns>The absolute conversion error, conservative relative-error denominator and exact derived key count.</returns>
    /// <remarks>
    ///     Magnitude is at least one and uses lower bounds on absolute analytic Bezier control components,
    ///     retaining the transform scale precision convention. All widths, including four, remain numeric:
    ///     quaternion normalization and sign handling belong exclusively to the rotation conversion path.
    /// </remarks>
    /// <exception cref="NotSupportedException">The key-count, Float32 value or timeline domain cannot be represented.</exception>
    internal static (double Error, double Magnitude, int KeyCount) AnalyzeNumeric(SceneBSplineCurve curve,
        CancellationToken token)
    {
        return SceneBSplineComponentConversion.Analyze(curve, token);
    }

    /// <summary>Emits numeric STEP, LINEAR or CUBICSPLINE keys using the same analytic traversal as numeric admission.</summary>
    /// <param name="curve">One through four unchanged source components; signed times remain available to a later clock stage.</param>
    /// <param name="token">Cancels before allocation and during construction of unpublished output.</param>
    /// <returns>Owned key times and numeric components with STEP for degree zero, LINEAR for one, and CUBICSPLINE otherwise.</returns>
    /// <remarks>
    ///     Key count and flattened value extent are checked before either output buffer is allocated.
    ///     Four-component values are never normalized or hemisphere-adjusted.
    /// </remarks>
    /// <exception cref="NotSupportedException">The key-count, Float32 value or timeline domain cannot be represented.</exception>
    /// <exception cref="OverflowException">The flattened derived value extent exceeds the managed array domain.</exception>
    internal static (float[] Times, float[] Values, SceneInterpolation Interpolation) LowerNumeric(
        SceneBSplineCurve curve, CancellationToken token)
    {
        return SceneBSplineComponentConversion.Lower(curve, token);
    }

    /// <summary>Retains bounded source representation metadata without copying a second control-point payload into GLB.</summary>
    internal static JsonObject Descriptor(SceneBSplineCurve curve)
    {
        return new JsonObject
        {
            ["degree"] = curve.Degree, ["componentCount"] = curve.ComponentCount,
            ["controlPointCount"] = curve.ControlPointCount, ["startSeconds"] = curve.StartSeconds,
            ["stopSeconds"] = curve.StopSeconds, ["isQuantized"] = curve.IsQuantized,
            ["bias"] = curve.Bias, ["multiplier"] = curve.Multiplier
        };
    }

    /// <summary>Rounds a nonnegative product upward even when a nonzero exact result underflows to double zero.</summary>
    /// <param name="left">The first nonnegative factor.</param>
    /// <param name="right">The second nonnegative factor.</param>
    /// <returns>Zero for an exact zero factor, otherwise a strictly positive upper enclosure.</returns>
#pragma warning disable S1244 // Exact zero factors have an exact zero product; all nonzero factors require an outward step even after underflow.
    private static double UpperProduct(double left, double right) =>
        left == 0 || right == 0 ? 0 : Math.BitIncrement(left * right);
#pragma warning restore S1244

    /// <summary>Rounds a nonnegative quotient upward without losing a nonzero subnormal result.</summary>
    /// <param name="numerator">The nonnegative numerator.</param>
    /// <param name="denominator">The finite strictly positive denominator.</param>
    /// <returns>Zero for a zero numerator, otherwise a strictly positive upper enclosure.</returns>
#pragma warning disable S1244 // Exact zero is preserved; a nonzero numerator must never lose its bound through representational underflow.
    private static double UpperQuotient(double numerator, double denominator) =>
        numerator == 0 ? 0 : Math.BitIncrement(numerator / denominator);
#pragma warning restore S1244
}
