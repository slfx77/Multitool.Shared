// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Defines the independent channel-value allowance for source-clock rounding.</summary>
/// <remarks>
///     Output key placement retains its separate ULP allowance. Existing source-curve conversions
///     subtract their certified error before clock admission. Source tangent precision is enclosed continuously;
///     inconclusive quaternion conditioning requires zero additional clock error instead of an invented allowance.
/// </remarks>
internal sealed class ModelGltfClockPrecision
{
    /// <summary>Captures the explicit error domain without changing any source units or values.</summary>
    private ModelGltfClockPrecision(double maximum, string domain, string unit, double factor,
        bool normalized, bool requireExact, double priorError = 0)
    {
        Core = new SceneClockPrecision(maximum, domain, unit, factor, normalized, requireExact, priorError);
    }

    /// <summary>The destination-neutral descriptor used by the shared clock conversion kernel.</summary>
    internal SceneClockPrecision Core { get; }

    /// <summary>The channel's normal maximum error in its declared domain.</summary>
    internal double Maximum => Core.Maximum;

    /// <summary>The bounded quantity, including certified prior conversion and excluding output key placement.</summary>
    internal string Domain => Core.Domain;

    /// <summary>The invariant unit of the value error.</summary>
    internal string Unit => Core.Unit;

    /// <summary>Whether prior conversion has reserved the allowance and clocks must introduce no additional value error.</summary>
    internal bool RequireExact => Core.RequireExact;

    /// <summary>The prior source-curve conversion's bound in the same domain and unit.</summary>
    internal double PriorError => Core.PriorError;

    /// <summary>Uses the established transform precision and source-unit conversion factor.</summary>
    /// <param name="source">The original channel, retaining any earlier source-curve conversion.</param>
    /// <param name="outputFactor">Positive source-unit and requested output scale used by planning and emission.</param>
    /// <param name="token">Cancels the same earlier conversion certificate used by planning.</param>
    /// <returns>The clock's channel-value policy.</returns>
    internal static ModelGltfClockPrecision Transform(SceneTransformTrack source, double outputFactor,
        CancellationToken token)
    {
        if (!double.IsFinite(outputFactor) || outputFactor <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(outputFactor));
        }

        token.ThrowIfCancellationRequested();
        var sourceTangents = ModelGltfSourceCurves.IsSource(source.Interpolation);
        var exact = false;
        var translationFactor = Math.BitIncrement(Math.BitIncrement(Math.Sqrt(3)) * outputFactor);
        var prior = PriorBound(source, outputFactor, token);
        if (sourceTangents)
        {
            var rotation = source.Property == SceneTransformProperty.Rotation;
            exact = !ModelGltfSourceTangentBounds.TryError(source.Times, source.Values, rotation ? 4 : 3,
                source.Interpolation, source.TbcParameters, source.TbcEndpoints, rotation,
                out var componentError, out var angularError, token);
            if (!exact)
            {
                prior = rotation
                    ? angularError
                    : source.Property == SceneTransformProperty.Translation && componentError > 0
                        ? Math.BitIncrement(componentError * translationFactor)
                        : componentError;
            }
        }

        return source.Property switch
        {
            SceneTransformProperty.Rotation => new ModelGltfClockPrecision(0.1,
                "clock and prior-conversion normalized local rotation", "degrees", 1, false, exact, prior),
            SceneTransformProperty.Translation => new ModelGltfClockPrecision(0.0005,
                "clock and prior-conversion local translation after output-unit scale", "meters",
                translationFactor, false, exact, prior),
            _ => new ModelGltfClockPrecision(0.000001, sourceTangents
                    ? "clock and tangent-conversion local scale component (conservative normalization denominator 1)"
                    : source.Spline is null
                        ? "clock-induced local scale component / max(1, reached analytic Bezier-control magnitude)"
                        : "clock and prior-conversion local scale component / max(1, source analytic Bezier-control magnitude)",
                "ratio", 1, source.Spline is null && !sourceTangents, exact, prior)
        };
    }

    /// <summary>Reuses the earlier stage's certificate without charging its keys to the document budget again.</summary>
    /// <param name="source">The original transform curve.</param>
    /// <param name="outputFactor">The translation-unit factor shared with the earlier stage.</param>
    /// <param name="token">Cancels analytic source-curve analysis.</param>
    /// <returns>The prior bound in degrees, output meters or normalized component ratio.</returns>
    private static double PriorBound(SceneTransformTrack source, double outputFactor, CancellationToken token)
    {
        if (source.Spline is null &&
            source.Interpolation is not (SceneInterpolation.GamebryoCounterWarpedNlerp
                or SceneInterpolation.GamebryoSquad))
        {
            return 0;
        }

        var budget = new ModelGltfSplineBudget();
        var limitations = new List<string>();
        var track = ModelGltfClockLowering.WithoutClock(source);
        var row = source.Spline is not null
            ? ModelGltfBSpline.Plan(track, 0, 0, outputFactor, budget, limitations, token)
            : source.Interpolation == SceneInterpolation.GamebryoSquad
                ? ModelGltfGamebryoSquadRotation.Plan(track, 0, 0, budget, limitations, token)
                : ModelGltfGamebryoRotation.Plan(track, 0, 0, budget, limitations, token);
        if (row.Outcome == ModelFidelityOutcome.Degraded ||
            row.Bounds is not { IsWithinLimit: true, ObservedError: { } error })
        {
            throw new NotSupportedException(
                "The preceding source-curve conversion has no admitted channel-value bound.");
        }

        return error;
    }

    /// <summary>Uses a normalized component allowance for morph weights, preserving prior tangent conversion budgets.</summary>
    /// <param name="source">The original morph channel, retaining its tangent units and TBC declarations.</param>
    /// <param name="token">Cancels source tangent analysis.</param>
    /// <returns>The established aggregate morph policy for channels requiring no subsequent packing.</returns>
    internal static ModelGltfClockPrecision Morph(SceneMorphTrack source, CancellationToken token = default)
    {
        return Morph(source, 0.000001, token);
    }

    /// <summary>Reserves a caller-supplied aggregate allowance for morph tangent conversion and clock rounding.</summary>
    /// <param name="source">The original morph channel, retaining its tangent units and TBC declarations.</param>
    /// <param name="maximumError">
    ///     The aggregate allowance reserved for tangent conversion and clocks, before any later
    ///     packing.
    /// </param>
    /// <param name="token">Cancels source tangent analysis.</param>
    /// <returns>The aggregate clock policy, using a conservative unit denominator for source-tangent curves.</returns>
    internal static ModelGltfClockPrecision Morph(SceneMorphTrack source, double maximumError,
        CancellationToken token = default)
    {
        if (!double.IsFinite(maximumError) || maximumError <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumError));
        }

        token.ThrowIfCancellationRequested();
        var sourceTangents = ModelGltfSourceCurves.IsSource(source.Interpolation);
        var prior = 0d;
        var exact = sourceTangents && !ModelGltfSourceTangentBounds.TryError(source.Times, source.Weights,
            source.TargetCount, source.Interpolation, source.TbcParameters, source.TbcEndpoints, false,
            out prior, out _, token);
        return new ModelGltfClockPrecision(maximumError, sourceTangents
                ? "clock and tangent-conversion morph component (conservative normalization denominator 1)"
                : "clock-induced morph component / max(1, reached analytic Bezier-control magnitude)",
            "ratio", 1, !sourceTangents, exact, exact ? 0 : prior);
    }

    /// <summary>Retains the original scalar spline's absolute conversion error before admitting its clock arithmetic.</summary>
    /// <param name="source">The original scalar target, including any source spline or tangent declarations.</param>
    /// <param name="maximumError">The aggregate curve and clock allowance reserved before scalar packing.</param>
    /// <param name="token">Cancels analytic spline or source tangent certification.</param>
    /// <returns>The aggregate scalar policy, using a conservative unit denominator for spline conversion.</returns>
    internal static ModelGltfClockPrecision MorphTarget(SceneMorphTargetTrack source, double maximumError,
        CancellationToken token)
    {
        if (!double.IsFinite(maximumError) || maximumError <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumError));
        }

        token.ThrowIfCancellationRequested();
        if (source.Weight.Spline is not { } spline)
        {
            return Morph(ModelGltfMorphTargetChannels.SourceScalar(source), maximumError, token);
        }

        var analysis = ModelGltfBSpline.AnalyzeNumeric(spline, token);
        return new ModelGltfClockPrecision(maximumError,
            "clock and spline-conversion morph component (conservative normalization denominator 1)",
            "ratio", 1, false, false, analysis.Error);
    }

    /// <summary>Certifies an ordinary property component without normalizing HDR values or treating width four as rotation.</summary>
    /// <param name="curve">The exact target-free source curve.</param>
    /// <param name="token">Cancels prior tangent or spline certification.</param>
    /// <returns>An absolute component allowance shared by source conversion and composed clocks.</returns>
    internal static ModelGltfClockPrecision Property(SceneCurve curve, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        double prior = 0;
        var exact = false;
        if (curve.State == SceneAnimationChannelState.Keyed)
        {
            if (curve.Spline is { } spline)
            {
                prior = ModelGltfBSpline.AnalyzeNumeric(spline, token).Error;
            }
            else if (ModelGltfSourceCurves.IsSource(curve.Interpolation))
            {
                exact = !ModelGltfSourceTangentBounds.TryError(curve.Times, curve.Values, curve.ComponentCount,
                    curve.Interpolation, curve.TbcParameters, curve.TbcEndpoints, false, out prior, out _, token);
            }
        }

        return new ModelGltfClockPrecision(ModelGltfPropertyCurves.StageAllowance,
            "clock and prior-conversion property component",
            "component", 1, false, exact, exact ? 0 : prior);
    }

    /// <summary>Combines the certified Euler-to-quaternion conversion error with the existing rotation clock allowance.</summary>
    /// <param name="priorErrorDegrees">The complete preceding conversion's conservative angular error in degrees.</param>
    /// <returns>The aggregate normalized local-rotation policy, including the original scalar-axis conversion.</returns>
    internal static ModelGltfClockPrecision Euler(double priorErrorDegrees)
    {
        if (!double.IsFinite(priorErrorDegrees) || priorErrorDegrees < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(priorErrorDegrees));
        }

        return new ModelGltfClockPrecision(0.1, "clock and Euler-conversion normalized local rotation", "degrees", 1,
            false, false, priorErrorDegrees);
    }

    /// <summary>Supplies the compatible direct-key helper's rotation or normalized scalar/vector policy.</summary>
    internal static ModelGltfClockPrecision Direct(bool rotation)
    {
        return rotation
            ? new ModelGltfClockPrecision(0.1, "clock-induced normalized local rotation", "degrees", 1, false, false)
            : new ModelGltfClockPrecision(0.000001,
                "clock-induced component / max(1, reached analytic Bezier-control magnitude)", "ratio", 1,
                true, false);
    }

    /// <summary>Converts a conservative curve bound into this policy's explicit domain with outward rounding.</summary>
    /// <param name="bound">Analytic channel perturbation bound from the same lowered curve.</param>
    /// <param name="rotation">Whether angular error rather than component error applies.</param>
    /// <returns>A conservative channel-value error; infinity cannot authorize an affine approximation.</returns>
    internal double Error((double AbsoluteComponentError, double ControlMagnitude, double AngularErrorDegrees) bound,
        bool rotation)
    {
        return Core.Error(bound, rotation);
    }

    /// <summary>Tests the aggregate bound without reusing the earlier conversion's portion of the allowance.</summary>
    internal bool Admits(double clockError)
    {
        return Core.Admits(clockError);
    }

    /// <summary>Adds bounds in the same domain, preserving exact zero and rounding nonzero sums outward.</summary>
    internal double Combined(double clockError)
    {
        return Core.Combined(clockError);
    }
}
