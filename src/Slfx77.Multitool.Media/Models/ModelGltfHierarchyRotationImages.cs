// SPDX-License-Identifier: 0BSD

using System.Numerics;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using A = Slfx77.Multitool.Media.Models.ModelGltfTrsDestinationArithmetic;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Encloses stored ordinary quaternion samples on a retained weighted or sine key branch.</summary>
/// <remarks>Source and destination form their own stored time fractions and normalize independently.
/// Rounded and fused weighted sums remain enclosed, with the existing four-ULP sine premise retained.
/// These optional images refine an already admitted
/// local proof; they do not replace its finite checks, change keys, or equate overlapping runtime images.
/// Work and auxiliary storage are constant per branch.</remarks>
internal static class ModelGltfHierarchyRotationImages
{
    /// <summary>Bounds ordinary SLERP followed by each consumer's actual normalization policy.</summary>
    /// <param name="keys">Finite increasing original Float32 key times.</param>
    /// <param name="window">Inclusive playback seconds before the last key, on the same interpolation branch.
    /// Terminal endpoint holds are handled separately by the caller.</param>
    /// <param name="first">The original first quaternion, before normalization.</param>
    /// <param name="last">The original last quaternion, retaining its authored sign.</param>
    /// <param name="source">Receives four source component images after binary64 normalization and Float32 storage.</param>
    /// <param name="destination">Receives four images after the destination's conditional binary32 normalization.</param>
    /// <returns>False, with empty outputs, when the branch or finite normalization domain is unqualified.</returns>
    internal static bool TryEnclose((float First, float Last) keys, (float First, float Last) window,
        Quaternion first, Quaternion last, out B[] source, out B[] destination)
        => TryEncloseWithRaw(keys, window, first, last, out source, out destination, out _);

    /// <summary>Retains the admitted stored source sample box for correlated normalization and matrix construction.</summary>
    /// <param name="keys">Finite increasing original Float32 key times.</param>
    /// <param name="window">Inclusive times on one unchanged interpolation branch, excluding the final hold.</param>
    /// <param name="first">First authored quaternion.</param>
    /// <param name="last">Last authored quaternion before sign alignment.</param>
    /// <param name="source">Normalized source component images.</param>
    /// <param name="destination">Independently sanitized destination component images.</param>
    /// <param name="rawSource">Complete stored source sample images before normalization.</param>
    /// <returns>True only after the original source and destination finite checks succeed; otherwise all outputs are empty.</returns>
    internal static bool TryEncloseWithRaw((float First, float Last) keys, (float First, float Last) window,
        Quaternion first, Quaternion last, out B[] source, out B[] destination, out B[] rawSource)
    {
        source = destination = rawSource = [];
        if (!float.IsFinite(keys.First) || !float.IsFinite(keys.Last) || keys.First >= keys.Last ||
            !float.IsFinite(window.First) || !float.IsFinite(window.Last) || window.First > window.Last ||
            window.First < keys.First || window.Last >= keys.Last || !Finite(first) || !Finite(last)) return false;
        var cosine = Quaternion.Dot(first, last);
        if (!float.IsFinite(cosine)) return false;
        if (cosine < 0)
        {
            last = -last;
            cosine = -cosine;
        }
        try
        {
            var numerator = B.FromBounds(window.First, window.Last) - B.Exact(keys.First);
            var denominator = B.Exact(keys.Last) - B.Exact(keys.First);
            var sourceAmount = UnitDomain(Store(numerator / denominator));
            var destinationAmount = UnitDomain(Store(Store(numerator) / Store(denominator)));
            var sourceRaw = Sample(first, last, sourceAmount, cosine);
            var destinationRaw = Sample(first, last, destinationAmount, cosine);
            var sourceImages = NormalizeSource(sourceRaw);
            var destinationImages = SanitizeDestination(destinationRaw);
            source = sourceImages;
            destination = destinationImages;
            rawSource = sourceRaw;
            return true;
        }
        catch (NotSupportedException)
        {
            return false;
        }
    }

    /// <summary>Encloses stored weights and the mandatory quaternion result on the selected unchanged SLERP branch.</summary>
    /// <param name="first">First retained key.</param><param name="last">Last key after exact sign alignment.</param>
    /// <param name="amount">Actual stored interpolation fraction, enclosed within zero and one.</param>
    /// <param name="cosine">The actual nonnegative stored key dot, after sign alignment.</param>
    /// <returns>Four mandatory Float32 result images covering fused and separately rounded products.</returns>
    /// <exception cref="NotSupportedException">The sine branch leaves its existing qualified constant domain.</exception>
    private static B[] Sample(Quaternion first, Quaternion last, B amount, float cosine)
    {
        var leftWeight = Store(B.Exact(1) - amount);
        var rightWeight = amount;
        if (cosine <= 1f - 1e-6f)
        {
            var omega = MathF.Acos(cosine);
            var inverseSine = 1 / MathF.Sin(omega);
            if (!float.IsFinite(omega) || !(omega > 0) || omega > Math.PI / 2 + .001 ||
                !float.IsFinite(inverseSine) || !(inverseSine > 0))
                throw new NotSupportedException("Ordinary quaternion images have unqualified sine constants.");
            leftWeight = SineWeight(leftWeight, omega, inverseSine);
            rightWeight = SineWeight(rightWeight, omega, inverseSine);
        }
        var a = Values(first);
        var b = Values(last);
        var result = new B[4];
        for (var lane = 0; lane < result.Length; lane++)
            result[lane] = Store(Optional(leftWeight * a[lane]) + Optional(rightWeight * b[lane]));
        if (cosine > 1f - 1e-6f)
            for (var lane = 0; lane < result.Length; lane++)
                result[lane] = ModelGltfWeightedInterpolationImages.Refine(result[lane], amount,
                    (float)a[lane].Low, (float)b[lane].Low, false);
        return result;
    }

    /// <summary>Bounds a stored sine weight using its actual argument domain and the unchanged four-ULP premise.</summary>
    /// <param name="amount">A stored amount or complement within zero and one.</param>
    /// <param name="omega">The qualified stored nonnegative angle.</param>
    /// <param name="inverseSine">The actual stored reciprocal-sine constant used by the sampler.</param>
    /// <returns>Every admitted Float32 sine result multiplied by the retained constant and stored again.</returns>
    /// <exception cref="NotSupportedException">An argument, sine, or product image is not finite.</exception>
    private static B SineWeight(B amount, float omega, float inverseSine)
    {
        var argument = Store(amount * B.Exact(omega));
        var sine = ModelGltfHierarchyTrsRotation.SinRange(argument, omega);
        // Four ulps are at most eight unit roundoffs times the local magnitude plus four
        // minimum subnormals. A singleton argument still retains this platform allowance.
        var error = A.Add(A.Multiply(8 * A.UnitRoundoff, sine.Magnitude()), 4d * float.Epsilon);
        var storedSine = Store(sine + B.Around(0, error));
        return Store(storedSine * B.Exact(inverseSine));
    }

    /// <summary>Encloses Core's ordered binary64 norm and divisions, then stores the four results.</summary>
    /// <param name="raw">Actual stored SLERP component images.</param>
    /// <returns>Normalized source images without introducing the destination's sanitation threshold.</returns>
    /// <exception cref="NotSupportedException">The norm is not proved positive and finite.</exception>
    internal static B[] NormalizeSource(B[] raw)
    {
        var squared = raw[0].Square() + raw[1].Square() + raw[2].Square() + raw[3].Square();
        var length = squared.Sqrt();
        RequireLength(length);
        var result = new B[4];
        for (var lane = 0; lane < result.Length; lane++) result[lane] = Store(raw[lane] / length);
        // Keep every original finite check and stored image before an independent dependency-aware proof.
        if (ModelGltfSourceNormalizationImages.TryEnclose(raw, out var candidate))
            for (var lane = 0; lane < result.Length; lane++)
            {
                var low = Math.Max(result[lane].Low, candidate[lane].Low);
                var high = Math.Min(result[lane].High, candidate[lane].High);
                if (low <= high) result[lane] = B.FromBounds(low, high);
            }
        return result;
    }

    /// <summary>Retains both destination outcomes when its rounded length comparison is unresolved.</summary>
    /// <param name="raw">Actual stored SLERP component images.</param>
    /// <returns>Raw, normalized, or united component images according to the proved comparison.</returns>
    /// <exception cref="NotSupportedException">A finite positive destination norm cannot be established.</exception>
    private static B[] SanitizeDestination(B[] raw)
    {
        var squared = raw[0].Square() + raw[1].Square() + raw[2].Square() + raw[3].Square();
        // Four positive stored products and their three additions cost less than gamma(7).
        // Sixteen unit roundoffs plus subnormal terms cover any association and fused subsets.
        var error = A.Add(A.Multiply(16 * A.UnitRoundoff, squared.High), 16d * float.Epsilon);
        var sum = squared + B.Around(0, error);
        var length = Store(B.FromBounds(Math.Max(0, sum.Low), sum.High).Sqrt());
        RequireLength(length);
        var difference = Store(length - B.Exact(1));
        var maximum = difference.Magnitude();
        const float threshold = .00769f;
        if (maximum <= threshold) return raw;
        var minimum = difference.Low <= 0 && difference.High >= 0
            ? 0 : Math.Min(Math.Abs(difference.Low), Math.Abs(difference.High));
        var result = new B[4];
        for (var lane = 0; lane < result.Length; lane++)
        {
            var normalized = Store(raw[lane] / length);
            result[lane] = minimum > threshold ? normalized : Hull(raw[lane], normalized);
        }
        return result;
    }

    /// <summary>Checks an actual divisor before any normalized images can be published.</summary>
    /// <param name="length">Enclosed runtime length.</param>
    /// <exception cref="NotSupportedException">The norm may be zero, negative, or nonfinite.</exception>
    private static void RequireLength(B length)
    {
        if (!(length.Low > 0) || !double.IsFinite(length.High))
            throw new NotSupportedException("An ordinary rotation has no finite positive normalization image.");
    }

    /// <summary>Restricts a monotone fraction to its independently known bracketed domain.</summary>
    /// <param name="amount">Rounded quotient of nonnegative, ordered time differences.</param>
    /// <returns>The enclosed stored amount between zero and one.</returns>
    private static B UnitDomain(B amount) => B.FromBounds(Math.Max(0, amount.Low), Math.Min(1, amount.High));

    /// <summary>Allows a product store to execute or disappear through fusion.</summary>
    /// <param name="value">The pre-store interval.</param><returns>Both execution images.</returns>
    private static B Optional(B value) => Hull(value, Store(value));

    /// <summary>Reuses the qualified monotone Float32 store with gradual underflow.</summary>
    /// <param name="value">Complete pre-store interval.</param><returns>Actual finite stored endpoints.</returns>
    /// <exception cref="NotSupportedException">The real input or its stored result is nonfinite.</exception>
    private static B Store(B value) => ModelGltfHeldQuaternionImages.Store(value);

    /// <summary>Contains two independently proved runtime alternatives.</summary>
    /// <param name="first">First image.</param><param name="second">Alternative image.</param>
    /// <returns>The smallest enclosing interval without recentering.</returns>
    private static B Hull(B first, B second) => B.FromBounds(Math.Min(first.Low, second.Low), Math.Max(first.High, second.High));

    /// <summary>Copies a raw stored quaternion without normalization or new arithmetic.</summary>
    /// <param name="value">Original XYZW components.</param><returns>Four singleton intervals.</returns>
    private static B[] Values(Quaternion value) => [B.Exact(value.X), B.Exact(value.Y), B.Exact(value.Z), B.Exact(value.W)];

    /// <summary>Rejects nonfinite input components before selecting a runtime branch.</summary>
    /// <param name="value">A retained quaternion.</param><returns>Whether all four components are finite.</returns>
    private static bool Finite(Quaternion value) =>
        float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z) && float.IsFinite(value.W);
}
