// SPDX-License-Identifier: 0BSD

using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Retains the common native normalization factor within each complete SSE rotation polynomial.</summary>
/// <remarks>
///     Original source admission, a stable contribution sign and the polynomial normalization branch
///     are caller premises. Prepared component nodes retain every native norm, factor and component-store loss.
///     The original SSE graph adds its own losses; only its exact-real image uses a correlated mean-value form.
///     No unit quaternion, curve-time correlation or different source matrix expression is assumed. Work and
///     scratch storage are O(1), with no repeated normalization, enumeration, allocation or retained cache.
/// </remarks>
internal static class SceneGranny2NormalizedRotationImages
{
    /// <summary>Encloses all nine stored SSE coefficients while preserving their common polynomial factor.</summary>
    /// <param name="raw">Four admitted stored curve-output ranges before the fixed contribution sign.</param>
    /// <param name="normalized">The four original finalized component graphs prepared from exactly those raw inputs.</param>
    /// <param name="result">Nine row-major basis lanes, changed only when the entire finite proof succeeds.</param>
    /// <param name="token">Cancels before the native graph, each reference lane and atomic publication.</param>
    /// <returns>True for a complete finite image; false leaves every result lane unchanged.</returns>
    /// <exception cref="ArgumentException">An input or output span has the wrong cardinality.</exception>
    /// <exception cref="OperationCanceledException">No partial basis image is published.</exception>
    /// <remarks>
    ///     The smooth lane is c + H(r)P(s)^2, with s equal to the exact-real sum of raw squares and H
    ///     the original quadratic quaternion lane. Its gradient is P(s)^2*dH/dr-k + 4*r-k*P(s)*P'(s)*H(r).
    ///     Global contribution negation cancels in every quadratic term. Runtime component rounding is still
    ///     charged through the supplied nodes, followed by every original SSE primitive and Float32 store.
    ///     The consumer must admit its original SSE basis before intersecting this independent image.
    /// </remarks>
    internal static bool TryEnclose(ReadOnlySpan<Bound> raw, ReadOnlySpan<Node> normalized,
        Span<Bound> result, CancellationToken token)
    {
        return TryEnclose(raw, normalized, result, [], token);
    }

    /// <summary>Also copies the already computed native errors for later complete point-polynomial contraction.</summary>
    /// <param name="raw">Four admitted raw source ranges, before the fixed contribution sign.</param>
    /// <param name="normalized">The four completed native finalization graphs for that same box.</param>
    /// <param name="result">Nine complete basis images, published only on success.</param>
    /// <param name="sseErrors">Empty or nine native basis errors; published with the complete basis image.</param>
    /// <param name="token">Cancels the shared native graph, each reference lane and publication.</param>
    /// <returns>Whether the entire finite image and requested errors were published.</returns>
    /// <exception cref="ArgumentException">An input or output span has an invalid cardinality.</exception>
    /// <exception cref="OperationCanceledException">Neither destination is partially published.</exception>
    /// <remarks>
    ///     This constant-work copy reuses the original nine-lane graph. It performs no extra normalization,
    ///     enumeration or native evaluation. Errors include every finalizer and SSE operation relative to c+H(r)P(s)^2.
    /// </remarks>
    internal static bool TryEnclose(ReadOnlySpan<Bound> raw, ReadOnlySpan<Node> normalized,
        Span<Bound> result, Span<double> sseErrors, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (raw.Length != 4 || normalized.Length != 4 || result.Length != 9 || sseErrors.Length is not (0 or 9))
        {
            throw new ArgumentException(
                "A normalized SSE basis requires two complete quaternions and nine result lanes.");
        }

        Span<Bound> centers = stackalloc Bound[4];
        Span<Bound> deltas = stackalloc Bound[4];
        for (var lane = 0; lane < raw.Length; lane++)
        {
            token.ThrowIfCancellationRequested();
            var value = raw[lane];
            if (!Finite(value))
            {
                return false;
            }

            var center = value.Center();
            if (!double.IsFinite(center) || center < value.Low || center > value.High)
            {
                return false;
            }

            centers[lane] = Bound.Exact(center);
            deltas[lane] = value - centers[lane];
        }

        Span<Node> execution = stackalloc Node[9];
        Span<Bound> image = stackalloc Bound[9];
        try
        {
            SceneGranny2TransformTaylor.CopySseRotation(normalized, execution, token);
            var norm = SquaredNorm(raw);
            var factor = SceneGranny2NormalizationImages.PolynomialReference(norm);
            var derivative = SceneGranny2NormalizationImages.PolynomialDerivative(norm);
            var factorSquared = factor.Square();
            var centerFactorSquared =
                SceneGranny2NormalizationImages.PolynomialReference(SquaredNorm(centers)).Square();
            for (var lane = 0; lane < image.Length; lane++)
            {
                token.ThrowIfCancellationRequested();
                var terms = Terms(lane);
                var quadratic = Quadratic(raw, terms);
                var reference = Bound.Exact(lane % 4 == 0 ? 1 : 0) + Quadratic(centers, terms) * centerFactorSquared;
                for (var component = 0; component < raw.Length; component++)
                {
                    var gradient = factorSquared * QuadraticGradient(raw, terms, component) +
                                   Bound.Exact(4) * raw[component] * factor * derivative * quadratic;
                    reference += gradient * deltas[component];
                }

                image[lane] = reference + Bound.Around(0, execution[lane].Error);
                if (!Finite(image[lane]))
                {
                    return false;
                }
            }
        }
        catch (NotSupportedException)
        {
            token.ThrowIfCancellationRequested();
            return false;
        }
        catch (ArithmeticException)
        {
            token.ThrowIfCancellationRequested();
            return false;
        }

        token.ThrowIfCancellationRequested();
        image.CopyTo(result);
        for (var lane = 0; lane < sseErrors.Length; lane++)
        {
            sseErrors[lane] = execution[lane].Error;
        }

        return true;
    }

    /// <summary>Encloses the squared norm without treating repeated square operands independently.</summary>
    /// <param name="raw">Four source intervals or exact midpoint constants.</param>
    /// <returns>The outward norm image.</returns>
    internal static Bound SquaredNorm(ReadOnlySpan<Bound> raw)
    {
        return raw[2].Square() + raw[1].Square() + raw[0].Square() + raw[3].Square();
    }

    /// <summary>Names the two signed products in each original row-vector SSE basis polynomial.</summary>
    /// <param name="lane">The row-major coefficient from zero through eight.</param>
    /// <returns>Two operand pairs and their signs; both terms have the unchanged factor two.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The coefficient ordinal is invalid.</exception>
    private static (int A, int B, int C, int D, int FirstSign, int SecondSign) Terms(int lane)
    {
        return lane switch
        {
            0 => (2, 2, 1, 1, -1, -1),
            1 => (0, 1, 2, 3, 1, 1),
            2 => (0, 2, 1, 3, 1, -1),
            3 => (0, 1, 2, 3, 1, -1),
            4 => (0, 0, 2, 2, -1, -1),
            5 => (1, 2, 0, 3, 1, 1),
            6 => (0, 2, 1, 3, 1, 1),
            7 => (1, 2, 0, 3, 1, -1),
            8 => (0, 0, 1, 1, -1, -1),
            _ => throw new ArgumentOutOfRangeException(nameof(lane))
        };
    }

    /// <summary>Encloses the lane's signed quadratic part before its shared squared normalization factor.</summary>
    /// <param name="raw">Four source component ranges.</param>
    /// <param name="terms">The original two signed products.</param>
    /// <returns>The outward quadratic image, without runtime rounding or the diagonal constant.</returns>
    private static Bound Quadratic(ReadOnlySpan<Bound> raw,
        (int A, int B, int C, int D, int FirstSign, int SecondSign) terms)
    {
        return Bound.Exact(2) * (Bound.Exact(terms.FirstSign) * Product(raw, terms.A, terms.B) +
                                 Bound.Exact(terms.SecondSign) * Product(raw, terms.C, terms.D));
    }

    /// <summary>Encloses one exact partial derivative of the original quadratic quaternion lane.</summary>
    /// <param name="raw">The complete raw quaternion box.</param>
    /// <param name="terms">The original signed product pairs.</param>
    /// <param name="component">The differentiation component from zero through three.</param>
    /// <returns>The outward linear derivative image.</returns>
    private static Bound QuadraticGradient(ReadOnlySpan<Bound> raw,
        (int A, int B, int C, int D, int FirstSign, int SecondSign) terms, int component)
    {
        return Bound.Exact(2) * (Bound.Exact(terms.FirstSign) * ProductDerivative(raw, terms.A, terms.B, component) +
                                 Bound.Exact(terms.SecondSign) * ProductDerivative(raw, terms.C, terms.D, component));
    }

    /// <summary>Preserves a square's repeated operand while enclosing cross-component products independently.</summary>
    /// <param name="raw">Four source ranges.</param>
    /// <param name="first">First component.</param>
    /// <param name="second">Second component.</param>
    /// <returns>The exact-real product image.</returns>
    private static Bound Product(ReadOnlySpan<Bound> raw, int first, int second)
    {
        return first == second ? raw[first].Square() : raw[first] * raw[second];
    }

    /// <summary>Differentiates one raw product without introducing rounded source operations.</summary>
    /// <param name="raw">Four source ranges.</param>
    /// <param name="first">First factor component.</param>
    /// <param name="second">Second factor component.</param>
    /// <param name="component">The differentiation component.</param>
    /// <returns>The outward exact-real product derivative.</returns>
    private static Bound ProductDerivative(ReadOnlySpan<Bound> raw, int first, int second, int component)
    {
        if (first == second)
        {
            return component == first ? Bound.Exact(2) * raw[first] : Bound.Exact(0);
        }

        if (component == first)
        {
            return raw[second];
        }

        return component == second ? raw[first] : Bound.Exact(0);
    }

    /// <summary>Checks finite ordered optional evidence before it can be published.</summary>
    /// <param name="value">The candidate interval.</param>
    /// <returns>True for two ordered finite endpoints.</returns>
    private static bool Finite(Bound value)
    {
        return double.IsFinite(value.Low) && double.IsFinite(value.High) && value.Low <= value.High;
    }
}
