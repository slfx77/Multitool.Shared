// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Arithmetic = Slfx77.Multitool.Media.Models.ModelGltfTrsDestinationArithmetic;

#pragma warning disable S1244 // Exact interval endpoint equality preserves the affine border without artificial widening.

namespace Slfx77.Multitool.Media.Models;

/// <summary>Connects certified Granny helper factors to actual local runtime matrices in the pinned SharpGLTF consumer.</summary>
/// <remarks>
/// This is the local link required by SceneHierarchyConversionNode, not a hierarchy, geometry, skinning or publication
/// certificate. Source/clock/selector/ideal-factor errors remain independent. The target is pinned SharpGLTF Core's
/// CurveSampler, SamplerTraits and AffineTransform on .NET 10, under the Core SLERP arithmetic premises. Other glTF
/// consumers are not automatically qualified. Exact binary32 playback seconds enter both source and target; caller
/// clock quantization, animation mixing, stale-channel state and values outside the certified window are excluded.
/// Work is O(keys), limited to 65,536 keys; additional live storage is constant and source buffers are only borrowed.
/// </remarks>
internal static class ModelGltfTrsDestinationCertificate
{
    /// <summary>Names the finite arithmetic premises that must accompany any later fidelity row using this evidence.</summary>
    internal const string RuntimeProfile = "pinned-sharpgltf-dotnet10-binary32-gradual-sin4ulp-v1";

    /// <summary>Certifies every actual factor interval and publishes only a complete immutable result.</summary>
    /// <param name="factors">The existing source-bound adaptive two-TRS result; no fitted keys are accepted.</param>
    /// <param name="token">Cancels before work and at every retained interval.</param>
    /// <returns>Source/target matrix envelopes and complete local conversion errors, without changing source controls.</returns>
    /// <exception cref="NotSupportedException">Time, quaternion, matrix or count bounds leave the named runtime domain.</exception>
    /// <exception cref="OperationCanceledException">No partial result is returned.</exception>
    internal static ModelGltfTrsDestinationResult Analyze(ModelGltfAnimatedAffineResult factors, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(factors);
        token.ThrowIfCancellationRequested();
        if (factors.Times.Count is < 1 or > ModelGltfAnimatedAffineConversion.MaximumKeys ||
            factors.Children.Count != factors.Times.Count || factors.Parents.Count != factors.Times.Count ||
            factors.Segments.Count != factors.Times.Count - 1)
            throw new NotSupportedException("Destination TRS certification requires a complete bounded factor result.");
        var child = new Bound[16];
        var parent = new Bound[16];
        double runtimeMaximum = 0, ordinaryMaximum = 0, bridgeMaximum = 0;
        Accumulate(factors, factors.FirstPoint, 0, 0, child, parent, true,
            ref runtimeMaximum, ref ordinaryMaximum, ref bridgeMaximum);
        for (var index = 0; index < factors.Segments.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var segment = factors.Segments[index];
            if (segment.Interpolation is not (SceneInterpolation.Step or SceneInterpolation.Linear))
                throw new NotSupportedException("Destination TRS certification admits complete STEP or LINEAR intervals only.");
            Accumulate(factors, segment, index, index + 1, child, parent, false,
                ref runtimeMaximum, ref ordinaryMaximum, ref bridgeMaximum);
        }
        var source = SourceEnvelope(factors, token);
        token.ThrowIfCancellationRequested();
        return new ModelGltfTrsDestinationResult(factors, source, new SceneAffineMatrixEnvelope(child),
            new SceneAffineMatrixEnvelope(parent), runtimeMaximum, ordinaryMaximum, bridgeMaximum);
    }

    /// <summary>Charges actual local matrix evaluation once before the hierarchy certificate charges factor multiplication.</summary>
    /// <param name="factors">Retained exact factor buffers.</param><param name="segment">Matching ideal factor evidence.</param>
    /// <param name="first">First factor key index.</param><param name="last">Last factor key index, equal for a point.</param>
    /// <param name="child">Receives the accumulated actual child envelope.</param><param name="parent">Receives its parent envelope.</param>
    /// <param name="initial">Whether this is the first complete point.</param><param name="runtimeMaximum">Destination-only maximum.</param>
    /// <param name="ordinaryMaximum">Complete ordinary-span maximum.</param><param name="bridgeMaximum">Complete transition maximum.</param>
    private static void Accumulate(ModelGltfAnimatedAffineResult factors, ModelGltfAnimatedAffineSegment segment,
        int first, int last, Bound[] child, Bound[] parent, bool initial,
        ref double runtimeMaximum, ref double ordinaryMaximum, ref double bridgeMaximum)
    {
        var linear = first != last && segment.Interpolation == SceneInterpolation.Linear;
        var fraction = linear ? Arithmetic.FractionError(factors.Times[first], factors.Times[last]) : 0;
        var childError = Arithmetic.FactorErrors(factors.Children[first], factors.Children[last], linear, fraction);
        var parentError = Arithmetic.FactorErrors(factors.Parents[first], factors.Parents[last], linear, fraction);
        var runtime = ProductError(segment.ChildMatrixEnclosure, childError, segment.ParentMatrixEnclosure, parentError);
        runtimeMaximum = Math.Max(runtimeMaximum, runtime);
        if (segment.MaximumBoundaryShiftSeconds > 0)
            bridgeMaximum = Math.Max(bridgeMaximum, Arithmetic.Add(segment.MaximumAbsoluteBridgedComponentError, runtime));
        else
            ordinaryMaximum = Math.Max(ordinaryMaximum, Arithmetic.Add(segment.MaximumAbsoluteComponentError, runtime));
        for (var lane = 0; lane < 16; lane++)
        {
            var a = Widen(segment.ChildMatrixEnclosure[lane], childError[lane]);
            var b = Widen(segment.ParentMatrixEnclosure[lane], parentError[lane]);
            child[lane] = initial ? a : Hull(child[lane], a);
            parent[lane] = initial ? b : Hull(parent[lane], b);
        }
    }

    /// <summary>Bounds the exact product of actual factors against their ideal factor product, without matrix-rounding duplication.</summary>
    /// <param name="child">Ideal child matrix envelope.</param><param name="childError">Actual child component deviations.</param>
    /// <param name="parent">Ideal parent matrix envelope.</param><param name="parentError">Actual parent component deviations.</param>
    /// <returns>Maximum absolute error of an exact-real matrix-product component.</returns>
    private static double ProductError(IReadOnlyList<Bound> child, double[] childError,
        IReadOnlyList<Bound> parent, double[] parentError)
    {
        double maximum = 0;
        for (var row = 0; row < 4; row++)
        {
            for (var column = 0; column < 3; column++)
            {
                double error = 0;
                for (var inner = 0; inner < 4; inner++)
                {
                    var a = row * 4 + inner;
                    var b = inner * 4 + column;
                    error = Arithmetic.Add(error, Arithmetic.Add(
                        Arithmetic.Multiply(childError[a], parent[b].Magnitude()), Arithmetic.Add(
                            Arithmetic.Multiply(child[a].Magnitude(), parentError[b]),
                            Arithmetic.Multiply(childError[a], parentError[b]))));
                }
                if (!double.IsFinite(error)) throw new NotSupportedException("Destination factor-product error is not finite.");
                maximum = Math.Max(maximum, error);
            }
        }
        return maximum;
    }

    /// <summary>Encloses the original runtime local through the retained output-time chord and its complete prior error.</summary>
    /// <param name="factors">Exact source/chord relationship.</param><param name="token">Cancels source-envelope traversal.</param>
    /// <returns>The finite actual source envelope in the same interval domain as the target factors.</returns>
    private static SceneAffineMatrixEnvelope SourceEnvelope(ModelGltfAnimatedAffineResult factors, CancellationToken token)
    {
        var input = factors.Input;
        var prior = input.MaximumAbsoluteComponentError;
        foreach (var segment in input.Segments)
        {
            token.ThrowIfCancellationRequested();
            prior = Math.Max(prior, segment.MaximumAbsoluteBridgeError);
        }
        var values = new Bound[16];
        for (var lane = 0; lane < 16; lane++) values[lane] = Bound.Exact(input.Values[lane]);
        for (var key = 1; key < input.Times.Count; key++)
        {
            token.ThrowIfCancellationRequested();
            for (var lane = 0; lane < 16; lane++) values[lane] = Hull(values[lane], Bound.Exact(input.Values[key * 16 + lane]));
        }
        for (var lane = 0; lane < 16; lane++)
        {
            if ((lane & 3) != 3) values[lane] = Widen(values[lane], prior);
        }
        return new SceneAffineMatrixEnvelope(values);
    }

    /// <summary>Encloses exact interval unions with the shared outward arithmetic.</summary>
    /// <param name="first">First interval.</param><param name="last">Second interval.</param><returns>Complete finite union enclosure.</returns>
    private static Bound Hull(Bound first, Bound last)
    {
        var low = Math.Min(first.Low, last.Low);
        var high = Math.Max(first.High, last.High);
        if (low == high) return Bound.Exact(low);
        var center = low * .5 + high * .5;
        return Bound.Around(center, Math.Max((Bound.Exact(center) - Bound.Exact(low)).High,
            (Bound.Exact(high) - Bound.Exact(center)).High));
    }

    /// <summary>Includes component evaluation error while leaving structural affine constants exact.</summary>
    /// <param name="value">Ideal component enclosure.</param><param name="error">Additional nonnegative runtime error.</param>
    /// <returns>The widened finite binary32 enclosure.</returns>
    private static Bound Widen(Bound value, double error)
    {
        var result = error > 0 ? value + Bound.Around(0, error) : value;
        if (!double.IsFinite(result.Low) || !double.IsFinite(result.High) || result.Magnitude() > float.MaxValue)
            throw new NotSupportedException("Destination runtime matrix envelope leaves finite binary32.");
        return result;
    }
}
#pragma warning restore S1244
