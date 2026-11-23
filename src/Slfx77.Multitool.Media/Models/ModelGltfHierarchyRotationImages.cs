// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models.Export;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using A = Slfx77.Multitool.Media.Models.ModelGltfTrsDestinationArithmetic;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Combines shared raw sampling with the pinned destination quaternion sanitation.</summary>
internal static class ModelGltfHierarchyRotationImages
{
    /// <summary>Bounds ordinary SLERP followed by each consumer's actual normalization policy.</summary>
    /// <param name="keys">Finite increasing original Float32 key times.</param>
    /// <param name="window">
    ///     Inclusive playback seconds before the last key, on the same interpolation branch.
    ///     Terminal endpoint holds are handled separately by the caller.
    /// </param>
    /// <param name="first">The original first quaternion, before normalization.</param>
    /// <param name="last">The original last quaternion, retaining its authored sign.</param>
    /// <param name="source">Receives four source component images after binary64 normalization and Float32 storage.</param>
    /// <param name="destination">Receives four images after the destination's conditional binary32 normalization.</param>
    /// <returns>False, with empty outputs, when the branch or finite normalization domain is unqualified.</returns>
    internal static bool TryEnclose((float First, float Last) keys, (float First, float Last) window,
        Quaternion first, Quaternion last, out B[] source, out B[] destination)
    {
        return TryEncloseWithRaw(keys, window, first, last, out source, out destination, out _);
    }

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
        if (!SceneTrsRotationImages.TrySample(keys, window, first, last, false, out var sourceRaw) ||
            !SceneTrsRotationImages.TrySample(keys, window, first, last, true, out var destinationRaw))
        {
            return false;
        }

        try
        {
            var sourceImages = SceneTrsRotationImages.NormalizeSource(sourceRaw);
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

    /// <summary>Encloses Core's ordered binary64 norm and divisions, then stores the four results.</summary>
    /// <param name="raw">Actual stored SLERP component images.</param>
    /// <returns>Normalized source images without introducing the destination's sanitation threshold.</returns>
    /// <exception cref="NotSupportedException">The norm is not proved positive and finite.</exception>
    internal static B[] NormalizeSource(B[] raw)
    {
        return SceneTrsRotationImages.NormalizeSource(raw);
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
        if (maximum <= threshold)
        {
            return raw;
        }

        var minimum = difference.Low <= 0 && difference.High >= 0
            ? 0
            : Math.Min(Math.Abs(difference.Low), Math.Abs(difference.High));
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
        {
            throw new NotSupportedException("An ordinary rotation has no finite positive normalization image.");
        }
    }

    /// <summary>Reuses the shared qualified monotone Float32 store with gradual underflow.</summary>
    private static B Store(B value)
    {
        return SceneTrsQuaternionImages.Store(value);
    }

    /// <summary>Contains the independently proved raw and normalized destination alternatives.</summary>
    private static B Hull(B first, B second)
    {
        return B.FromBounds(Math.Min(first.Low, second.Low), Math.Max(first.High, second.High));
    }
}
