// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Reuses numeric source conversion and union packing while retaining their independent angular allowances.</summary>
internal sealed class ModelGltfEulerPreparation
{
    /// <summary>Stores bounded standard axis polynomials and the global source-evaluation allowance.</summary>
    /// <param name="curve">The packed XYZ angles, without quaternion interpretation.</param>
    /// <param name="sourceError">The conservative source-to-reference angular error in radians.</param>
    private ModelGltfEulerPreparation(ModelGltfNumericCurve curve, double sourceError)
    {
        Curve = curve;
        SourceErrorRadians = sourceError;
    }

    /// <summary>The complete source-time union of independent XYZ axis polynomials.</summary>
    internal ModelGltfNumericCurve Curve { get; }

    /// <summary>Global angular allowance for source conversion, packing and source arithmetic.</summary>
    internal double SourceErrorRadians { get; }

    /// <summary>Prepares three scalar axes without manufacturing transform or morph targets.</summary>
    /// <param name="track">The original XYZ track, whose common clock is lowered separately.</param>
    /// <param name="token">Cancels every source traversal and bounded numeric allocation.</param>
    /// <returns>The packed source-time polynomials and independently accounted angular allowance.</returns>
    internal static ModelGltfEulerPreparation Create(SceneEulerRotationTrack track, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(track);
        if (track.Order != SceneEulerOrder.Xyz)
        {
            throw new NotSupportedException("Only explicitly declared XYZ Euler composition is supported.");
        }

        SceneCurve[] axes = [track.X, track.Y, track.Z];
        var start = float.PositiveInfinity;
        foreach (var axis in axes)
        {
            if (axis.ComponentCount != 1)
            {
                throw new InvalidDataException("Euler axes require one numeric component each.");
            }

            if (axis.State == SceneAnimationChannelState.Keyed)
            {
                start = Math.Min(start, axis.Spline?.StartSeconds ?? axis.Times[0]);
            }
        }

        if (float.IsPositiveInfinity(start))
        {
            start = 0;
        }

        var sources = new ModelGltfNumericComponent[3];
        var sourceError = Bound.Exact(0);
        for (var axis = 0; axis < 3; axis++)
        {
            var lowered = Lower(axes[axis], start, token, out var prior);
            sources[axis] = new ModelGltfNumericComponent(lowered, 0, axis);
            sourceError += Bound.Exact(prior);
            sourceError += Bound.Exact(ScalarRounding(axes[axis], lowered, prior, token));
        }

        var packed = ModelGltfNumericPacking.Build(sources, 3, null, true, token, out _, out _, out var packingError,
            .00004, maximumKeys: 3 * ModelGltfPropertyCurves.MaximumKeys, allowSignedTimes: true)!;
        // Euler composition is 1-Lipschitz in the sum of axis-angle errors, independent of winding.
        sourceError += Bound.Exact(3) * Bound.Exact(packingError);
        // For each MathF sine/cosine, reserve absolute 2^-20 (at least eight unit-scale Float32 ulps).
        // Six such terms, two Hamilton products and double normalization followed by Float32 storage
        // are covered by 64 times that radius in SO(3). STEP output uses the same runtime kernel;
        // counting it twice also covers the independently normalized emitted endpoint direction.
        sourceError +=
            Bound.Exact(packed.Interpolation == SceneInterpolation.Step ? 128d / 1_048_576 : 64d / 1_048_576);
        return new ModelGltfEulerPreparation(packed, sourceError.High);
    }

    /// <summary>Converts one exact scalar representation through the existing analytic numeric implementations.</summary>
    /// <param name="source">The original scalar axis.</param>
    /// <param name="constantTime">The actual source-domain start, avoiding a synthetic zero knot on signed keyed tracks.</param>
    /// <param name="token">Cancels conversion and certification.</param>
    /// <param name="error">The absolute source-polynomial conversion error in radians.</param>
    /// <returns>A borrowed ordinary curve or bounded derived numeric arrays.</returns>
    private static ModelGltfNumericCurve Lower(SceneCurve source, float constantTime, CancellationToken token,
        out double error)
    {
        token.ThrowIfCancellationRequested();
        error = 0;
        if (source.State == SceneAnimationChannelState.Constant)
        {
            return new ModelGltfNumericCurve([constantTime], source.StaticValue!, 1, SceneInterpolation.Step);
        }

        var count = source.Spline?.ControlPointCount ?? source.Times.Count;
        if (count > ModelGltfPropertyCurves.MaximumKeys)
        {
            throw new NotSupportedException("An Euler axis exceeds the 65,536-key numeric preparation limit.");
        }

        if (source.Spline is { } spline)
        {
            error = ModelGltfBSpline.AnalyzeNumeric(spline, token).Error;
            var lowered = ModelGltfBSpline.LowerNumeric(spline, token);
            return new ModelGltfNumericCurve(lowered.Times, lowered.Values, 1, lowered.Interpolation);
        }

        if (ModelGltfSourceCurves.IsSource(source.Interpolation))
        {
            if (!ModelGltfSourceTangentBounds.TryError(source.Times, source.Values, 1, source.Interpolation,
                    source.TbcParameters, source.TbcEndpoints, false, out error, out _, token))
            {
                throw new NotSupportedException(
                    "Euler source tangent conversion has no finite continuous component certificate.");
            }

            var lowered = ModelGltfSourceCurves.Lower(source.Times, source.Values, 1, source.Interpolation,
                source.TbcParameters, source.TbcEndpoints, token);
            return new ModelGltfNumericCurve(source.Times, lowered.Values, 1, lowered.Interpolation);
        }

        return new ModelGltfNumericCurve(source.Times, source.Values, 1, source.Interpolation);
    }

    /// <summary>Bounds Core's scalar evaluation separately from the exact-real polynomial conversion.</summary>
    /// <param name="source">The original scalar sampling policy.</param>
    /// <param name="lowered">Its ordinary polynomial before union subdivision.</param>
    /// <param name="conversionError">The previously certified absolute conversion radius.</param>
    /// <param name="token">Cancels source coefficient traversal.</param>
    /// <returns>The global absolute angle radius from binary64 evaluation and final Float32 rounding.</returns>
    /// <remarks>
    ///     Bernstein controls bound reached magnitudes. Original B-spline controls additionally bound
    ///     Cox-de Boor arithmetic and its knot-parameter displacement. The deliberately loose 2048*u*N bound
    ///     covers the fixed degree-three arithmetic, signed endpoint subtraction and at most N parameter cells;
    ///     it does not shrink under later subdivision. Hermite/TBC use their already computed Float32 tangents.
    /// </remarks>
    private static double ScalarRounding(SceneCurve source, ModelGltfNumericCurve lowered, double conversionError,
        CancellationToken token)
    {
        if (source.State == SceneAnimationChannelState.Constant || source.Interpolation == SceneInterpolation.Step ||
            source.Spline?.Degree == 0)
        {
            return 0;
        }

        var magnitude = 0d;
        if (source.Spline is { } spline)
        {
            for (var key = 0; key < spline.ControlPointCount; key++)
            {
                token.ThrowIfCancellationRequested();
                var value = spline.IsQuantized
                    ? spline.Bias!.Value + spline.QuantizedControlPoints[key] / 32767f * spline.Multiplier!.Value
                    : spline.ControlPoints[key];
                magnitude = Math.Max(magnitude, Math.Abs((double)value));
            }
        }

        var cubic = lowered.Interpolation == SceneInterpolation.CubicSpline;
        for (var key = 0; key < lowered.Times.Count; key++)
        {
            token.ThrowIfCancellationRequested();
            var value = Bound.Exact(lowered.Values[key * (cubic ? 3 : 1) + (cubic ? 1 : 0)]);
            magnitude = Math.Max(magnitude, value.Magnitude());
            if (!cubic || key + 1 == lowered.Times.Count)
            {
                continue;
            }

            var third = (Bound.Exact(lowered.Times[key + 1]) - Bound.Exact(lowered.Times[key])) / Bound.Exact(3);
            magnitude = Math.Max(magnitude, (value + third * Bound.Exact(lowered.Values[key * 3 + 2])).Magnitude());
            magnitude = Math.Max(magnitude, (Bound.Exact(lowered.Values[(key + 1) * 3 + 1]) -
                                             third * Bound.Exact(lowered.Values[(key + 1) * 3])).Magnitude());
        }

        var scale = Bound.Exact(magnitude) + Bound.Exact(conversionError);
        var arithmetic = Bound.Exact(2048d / 9_007_199_254_740_992d) * Bound.Exact(Math.Max(1, lowered.Times.Count)) *
                         (scale + Bound.Exact(1));
        var roundedMagnitude = scale + arithmetic;
        return (arithmetic + roundedMagnitude / Bound.Exact(16_777_216) + Bound.Exact(float.Epsilon)).High;
    }

    /// <summary>Extracts one packed scalar polynomial per axis using both original one-sided derivatives.</summary>
    /// <param name="span">The zero-based packed source interval.</param>
    /// <param name="controls">Twelve destination XYZ Bernstein controls.</param>
    internal void ReadControls(int span, Span<Bound> controls)
    {
        var cubic = Curve.Interpolation == SceneInterpolation.CubicSpline;
        var third = (Bound.Exact(Curve.Times[span + 1]) - Bound.Exact(Curve.Times[span])) / Bound.Exact(3);
        for (var axis = 0; axis < 3; axis++)
        {
            var first = Bound.Exact(Curve.Values[(span * (cubic ? 3 : 1) + (cubic ? 1 : 0)) * 3 + axis]);
            var last = Bound.Exact(Curve.Values[((span + 1) * (cubic ? 3 : 1) + (cubic ? 1 : 0)) * 3 + axis]);
            controls[axis] = first;
            controls[9 + axis] = last;
            controls[3 + axis] =
                cubic
                    ? first + third * Bound.Exact(Curve.Values[(span * 3 + 2) * 3 + axis])
                    : (Bound.Exact(2) * first + last) / Bound.Exact(3);
            controls[6 + axis] =
                cubic
                    ? last - third * Bound.Exact(Curve.Values[(span + 1) * 9 + axis])
                    : (first + Bound.Exact(2) * last) / Bound.Exact(3);
        }
    }
}
