// SPDX-License-Identifier: 0BSD

using System.Numerics;
using SharpGLTF.Transforms;
using Slfx77.Multitool.Core.Models.Export;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using A = Slfx77.Multitool.Media.Models.ModelGltfTrsDestinationArithmetic;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Compares the same retained quaternion keys under Core and the pinned SharpGLTF runtime.</summary>
/// <remarks>The common reference is the normalized sine-weight expression using the actual Float32 dot,
/// Acos and reciprocal-Sin constants. No endpoint-chord deviation is charged as a conversion loss. The existing
/// .NET 10 and four-ulp MathF.Sin premises apply; all other operations have explicit round-to-nearest bounds.</remarks>
internal static class ModelGltfHierarchyTrsRotation
{
    /// <summary>Encloses held source/destination quaternions after their actual, possibly different normalization.</summary>
    /// <param name="sourceValue">The finite retained source quaternion before any source normalization.</param>
    /// <param name="writtenValue">The finite quaternion passed to the destination's affine transform.</param>
    /// <param name="normalizeSource">Whether the source sampler normalizes this held value.</param>
    /// <returns>The source reference, separate displacement bounds, reference norm bound, and exact stored source and destination images.</returns>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Sonar", "S1244", Justification =
        "Only identical finite stored components prove zero held displacement; approximate equality would discard real error.")]
    internal static (B[] Reference, double SourceError, double DestinationError, double ReferenceNorm,
        B[]? SourceImages, B[]? DestinationImages) Held(
        Quaternion sourceValue, Quaternion writtenValue, bool normalizeSource)
    {
        var source = normalizeSource ? NormalizeSource(sourceValue) : sourceValue;
        var destination = new AffineTransform(Vector3.One, writtenValue, Vector3.Zero).Rotation;
        var difference = new B[4];
        var reference = Values(source);
        var target = Values(destination);
        for (var lane = 0; lane < 4; lane++) difference[lane] = target[lane] - reference[lane];
        // Equal retained components have exactly zero numeric displacement. Sending that fact through
        // outward subtraction/square-root would introduce an artificial perturbation and hide exact cases.
        var destinationError = source.Equals(destination) ? 0 : SceneQuaternionGeometry.Norm(difference).High;
        return (reference, 0, destinationError,
            SceneQuaternionGeometry.Norm(reference).High, reference, target);
    }

    /// <summary>Bounds every source and target sample on a subset of one unchanged LINEAR quaternion segment.</summary>
    /// <param name="first">Original first XYZW key, also written verbatim.</param>
    /// <param name="last">Original last key, also written verbatim.</param>
    /// <param name="amount">Exact stored-time fraction interval, before either sampler's division rounding.</param>
    /// <param name="fractionError">A bound covering both source and destination fraction rounding.</param>
    /// <returns>Common normalized reference and separate runtime quaternion vector errors; actual images remain unqualified.</returns>
    internal static (B[] Reference, double SourceError, double DestinationError, double ReferenceNorm,
        B[]? SourceImages, B[]? DestinationImages) Linear(
        Quaternion first, Quaternion last, B amount, double fractionError)
        => Linear(first, last, amount, fractionError, out _, out _);

    /// <summary>Retains optional component evidence from the same admitted raw interpolation errors and normalization reference.</summary>
    /// <param name="first">Original first XYZW key, also retained by the destination.</param>
    /// <param name="last">Original last key with its authored sign.</param>
    /// <param name="amount">Common exact stored-time fraction interval before either sampler's independent rounding.</param>
    /// <param name="fractionError">The unchanged bound covering both sampler fractions.</param>
    /// <param name="sourceComponents">Receives four source normalization/store errors, or an empty array if optional evidence is unavailable.</param>
    /// <param name="destinationComponents">Receives four destination sanitation errors, or an empty array if optional evidence is unavailable.</param>
    /// <returns>The original reference, scalar errors, norm and image fields without modification.</returns>
    /// <exception cref="NotSupportedException">The original interpolation or finite normalization profile cannot be admitted.</exception>
    /// <remarks>Both weighted and sine branches already bound independent raw executions against one same-time
    /// exact-real quaternion. This reuses those four bounds; it does not assume equal rounded fractions, sine values,
    /// raw samples or normalization results. Original scalar admission completes before optional component work.
    /// Work and auxiliary storage are constant per branch.</remarks>
    internal static (B[] Reference, double SourceError, double DestinationError, double ReferenceNorm,
        B[]? SourceImages, B[]? DestinationImages) Linear(
        Quaternion first, Quaternion last, B amount, double fractionError,
        out double[] sourceComponents, out double[] destinationComponents)
    {
        sourceComponents = destinationComponents = [];
        var source = SceneTrsRotationBounds.Linear(first, last, amount, fractionError);
        var reference = source.Reference;
        var norm = source.Norm;
        var rawError = source.RawError;
        var normalizedError = (B.Exact(rawError) / (B.Exact(norm.Low) - B.Exact(rawError))).High;
        var normalizedTarget = A.Add(normalizedError, 64 * A.UnitRoundoff);
        var rawTarget = A.Add(rawError, (norm - B.Exact(1)).Magnitude());
        var actualLow = (B.Exact(norm.Low) - B.Exact(rawError)).Low;
        var actualHigh = A.Add(norm.High, rawError);
        var lengthError = A.Multiply(16 * A.UnitRoundoff, actualHigh);
        // Sanitized uses abs(Length()-1) > 0.00769. Include the Length and subtraction rounding before
        // selecting a branch; an unresolved comparison retains both possible normalization outcomes.
        var computedLow = (B.Exact(actualLow) - B.Exact(lengthError)).Low;
        var computedHigh = (B.Exact(actualHigh) + B.Exact(lengthError)).High;
        var skipped = computedLow > 1 - (double).00769f && computedHigh < 1 + (double).00769f;
        var normalized = computedLow > 1 + (double).00769f || computedHigh < 1 - (double).00769f;
        var targetError = skipped ? rawTarget : Math.Max(rawTarget, normalizedTarget);
        if (normalized) targetError = normalizedTarget;
        ModelGltfQuaternionComponentErrors.TryEnclose(reference, norm, source.RawComponents,
            out sourceComponents, out destinationComponents);
        return (reference, source.SourceError, targetError, 1, null, null);
    }

    /// <summary>Intersects an admitted normalized weighted reference with its common-fraction affine chord.</summary>
    /// <param name="reference">Four original normalized component images, refined in place only on valid overlap.</param>
    /// <param name="first">Four retained exact first-key components.</param>
    /// <param name="last">Four retained exact final-key components after the original sign alignment.</param>
    /// <param name="amount">The reference's single exact or stored interpolation fraction domain.</param>
    /// <param name="norm">The original admitted positive norm of the same reference numerator.</param>
    /// <param name="complementError">Zero for the exact complement, or the admitted bound on stored (1-r) minus (1-r).</param>
    /// <remarks>The identity c*A+r*B = A+r*(B-A)+(c-(1-r))*A preserves the common fraction.
    /// This tightens only the reference image after original scalar, finite and norm admission; it does not
    /// identify source/destination executions, change their roundoff bounds or alter sine interpolation.
    /// Work and auxiliary storage are constant for four lanes.</remarks>
    internal static void RefineWeightedReference(B[] reference, B[] first, B[] last, B amount,
        B norm, double complementError)
        => SceneTrsRotationBounds.RefineWeightedReference(reference, first, last, amount, norm, complementError);

    /// <summary>Encloses sine by its unit Lipschitz constant around a rigorously enclosed polynomial center.</summary>
    /// <param name="argument">An outward argument interval independently known to lie between zero and omega.</param>
    /// <param name="omega">The finite positive angle already admitted below pi/2 plus .001.</param>
    /// <returns>The mathematical sine image without the separately charged runtime four-ULP allowance.</returns>
    internal static B SinRange(B argument, float omega)
        => SceneTrsRotationBounds.SinRange(argument, omega);

    /// <summary>Mirrors the qualified source's held-key binary64 normalization and final Float32 stores.</summary>
    private static Quaternion NormalizeSource(Quaternion value)
        => SceneTrsRotationBounds.NormalizeHeld(value);

    /// <summary>Copies exact quaternion components into constant interval lanes.</summary>
    private static B[] Values(Quaternion value) => [B.Exact(value.X), B.Exact(value.Y), B.Exact(value.Z), B.Exact(value.W)];

    /// <summary>Retains already enclosed finite endpoints without midpoint cancellation or additional widening.</summary>
    internal static B Hull(double low, double high)
        => SceneTrsRotationBounds.Hull(low, high);
}
