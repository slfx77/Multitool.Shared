// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>
///     Measures the declared source-space RGB multiplication discrepancy for admitted simple glTF base-color
///     multiplication.
/// </summary>
internal static class ModelGltfVertexShading
{
    /// <summary>The fixed maximum number of actual vertex/channel/texture-value comparisons in one measurement.</summary>
    internal const long MaximumPairEvaluations = 8L * 1024 * 1024;

    /// <summary>The accepted per-channel display-space discrepancy for the measured stored-value operation.</summary>
    internal const double MaximumDisplayError = 1d / 255;

    private const string Scope = "This evidence covers declared stored-value RGB multiplication only. " +
                                 "Texture filtering, vertex interpolation, lighting, material factors and other shading operations require separate admission.";

    /// <summary>
    ///     Resolves the primary-color shading row using actual source values and each matching texture channel's distinct
    ///     bytes.
    /// </summary>
    /// <param name="primitive">The original immutable primitive with its exact primary source-color binding.</param>
    /// <param name="baseColorTexture">Prepared RGBA8 base-color samples, or null for a constant white texture.</param>
    /// <param name="target">The original primitive's exact document identity.</param>
    /// <param name="cancellationToken">Cancels admission, texture scanning and bounded groups of pair evaluations.</param>
    /// <returns>A resolved shading row, or null when no explicit primary color binding changes legacy behavior.</returns>
    /// <exception cref="ArgumentException">The target does not identify a primitive.</exception>
    /// <exception cref="ArgumentNullException">The primitive or target is null.</exception>
    /// <exception cref="OperationCanceledException">The operation is canceled before a complete measurement exists.</exception>
    /// <remarks>
    ///     Application adapters and material lowering must separately admit simple multiplication and the texture's
    ///     declared display-space interpretation. This helper does not infer game shading from a filename, material label or
    ///     pixels.
    ///     Auxiliary storage is fixed: at most 256 bytes per RGB channel and one transfer lookup table. Large pair domains
    ///     return
    ///     Degraded without a claimed measurement; unsupported source storage never falls back to legacy vertex colors.
    /// </remarks>
    internal static ModelFidelityRow? Apply(ScenePrimitive primitive, DecodedImage? baseColorTexture,
        SceneElementRef target, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(primitive);
        ArgumentNullException.ThrowIfNull(target);
        if (target.Kind != SceneElementKind.Primitive)
        {
            throw new ArgumentException("Vertex shading evidence requires an exact primitive identity.",
                nameof(target));
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (primitive.PrimaryColorAttributeIndex is null)
        {
            return null;
        }

        var admission = ModelGltfVertexColors.Plan(primitive, target.Index!.Value, target.PrimitiveIndex!.Value,
            cancellationToken);
        if (!admission.IsSupported)
        {
            return Row(target, ModelFidelityOutcome.Degraded, "colors.shading-source-unsupported",
                "Source color admission failed (" + admission.LimitationCode + "): " +
                admission.StorageFidelity!.Description, null);
        }

        if (admission.ClippedComponentCount > 0)
        {
            return Row(target, ModelFidelityOutcome.Degraded, "colors.shading-clipped-source",
                "Finite source RGBA components were clipped for unit-range output. Source clipping order and its interaction with material operations are not established; no shading-error bound or rendering equivalence is asserted.",
                null);
        }

        var stream = primitive.Attributes[primitive.PrimaryColorAttributeIndex.Value];
        if (stream.ColorSpace == SceneColorSpace.Linear)
        {
            return Row(target, ModelFidelityOutcome.Metadata, "colors.shading-linear-source",
                "The source declares linear RGB, so no gamma-space multiplication comparison applies. FLOAT representation evidence remains in the separate color-storage row.",
                null);
        }

        Span<byte> channelValues = stackalloc byte[3 * 256];
        Span<int> channelCounts = stackalloc int[3];
        channelCounts.Clear();
        CollectChannelValues(baseColorTexture, channelValues, channelCounts, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        var evaluations = (long)primitive.Vertices.Count * (channelCounts[0] + channelCounts[1] + channelCounts[2]);
        if (evaluations > MaximumPairEvaluations)
        {
            return Row(target, ModelFidelityOutcome.Degraded, "colors.shading-work-budget",
                FormattableString.Invariant(
                    $"The stored-value domain needs {evaluations} pair evaluations, exceeding the {MaximumPairEvaluations} limit. No measured error is asserted."),
                null);
        }

        Span<double> textureLinear = stackalloc double[256];
        for (var value = 0; value < textureLinear.Length; value++)
        {
            textureLinear[value] = TextureToLinear(value / 255d);
        }

        double observed = 0;
        long completed = 0;
        for (var vertex = 0; vertex < primitive.Vertices.Count; vertex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var source = ModelGltfVertexColors.ReadSourceColor(primitive, vertex);
            for (var channel = 0; channel < 3; channel++)
            {
                var gammaColor = Channel(source, channel);
                var emittedLinear = ModelGltfVertexColors.ToLinear(gammaColor);
                for (var index = 0; index < channelCounts[channel]; index++)
                {
                    if ((completed++ & 1023) == 0)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                    }

                    var value = channelValues[channel * 256 + index];
                    var emittedDisplay = ToDisplay(textureLinear[value] * emittedLinear);
                    var sourceDisplay = value / 255d * gammaColor;
                    observed = Math.Max(observed, Math.Abs(emittedDisplay - sourceDisplay));
                }
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        var acceptable = observed <= MaximumDisplayError;
        return Row(target, acceptable ? ModelFidelityOutcome.Approximated : ModelFidelityOutcome.Degraded,
            acceptable ? "colors.shading-within-bound" : "colors.shading-over-bound",
            FormattableString.Invariant(
                $"Measured {evaluations} matching-channel pairs using the exact emitted FLOAT color EOTF values; maximum display-space discrepancy is {observed:R}."),
            new ModelFidelityBounds("stored-value-rgb-multiplication", "normalized-display-channel",
                MaximumDisplayError, observed));
    }

    /// <summary>Collects distinct stored bytes independently for each RGB channel without retaining a Cartesian product.</summary>
    /// <param name="image">Borrowed prepared pixels, or null for white.</param>
    /// <param name="values">Three fixed 256-byte channel regions populated only up to their returned count.</param>
    /// <param name="counts">Three zero-initialized counts updated in place.</param>
    /// <param name="cancellationToken">Cancels bounded pixel scan groups.</param>
    private static void CollectChannelValues(DecodedImage? image, Span<byte> values, Span<int> counts,
        CancellationToken cancellationToken)
    {
        if (image is null)
        {
            for (var channel = 0; channel < 3; channel++)
            {
                values[channel * 256] = 255;
                counts[channel] = 1;
            }

            return;
        }

        Span<bool> seen = stackalloc bool[3 * 256];
        seen.Clear();
        var pixels = image.Pixels.Span;
        for (var offset = 0; offset < pixels.Length; offset += 4)
        {
            if ((offset & 4095) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            for (var channel = 0; channel < 3; channel++)
            {
                var value = pixels[offset + channel];
                var key = channel * 256 + value;
                if (seen[key])
                {
                    continue;
                }

                seen[key] = true;
                values[channel * 256 + counts[channel]++] = value;
            }

            if (counts[0] + counts[1] + counts[2] == 3 * 256)
            {
                return;
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>Reads one RGB component from the already admitted source-space tuple.</summary>
    /// <param name="color">The source value before color-space conversion.</param>
    /// <param name="channel">Zero-based RGB channel index.</param>
    /// <returns>The exact float32 source component used by the color lowerer.</returns>
    private static float Channel(Vector4 color, int channel)
    {
        return channel == 0 ? color.X : channel == 1 ? color.Y : color.Z;
    }

    /// <summary>Evaluates the sRGB texture transfer function in the measurement domain without quantizing its result.</summary>
    /// <param name="sample">An actual stored texture byte normalized to [0,1].</param>
    /// <returns>The analytic linear sample used in the prescribed multiplication comparison.</returns>
    private static double TextureToLinear(double sample)
    {
        return sample <= 0.04045 ? sample / 12.92 : Math.Pow((sample + 0.055) / 1.055, 2.4);
    }

    /// <summary>Returns the analytic display-space value after multiplying the texture and emitted FLOAT color.</summary>
    /// <param name="linear">The nonnegative unit-range linear product.</param>
    /// <returns>The normalized sRGB display-space product.</returns>
    private static double ToDisplay(double linear)
    {
        return linear <= 0.0031308 ? linear * 12.92 : 1.055 * Math.Pow(linear, 1 / 2.4) - 0.055;
    }

    /// <summary>Creates one resolved row whose scope never claims complete rendering fidelity.</summary>
    /// <param name="target">The unchanged original primitive identity.</param>
    /// <param name="outcome">Measured or explicitly limited fidelity.</param>
    /// <param name="reason">The invariant classification reason.</param>
    /// <param name="description">Concrete admission or measurement evidence.</param>
    /// <param name="bounds">The actual measured RGB discrepancy, or null when no comparison was established.</param>
    /// <returns>The replacement for the existing pending vertex-color shading row.</returns>
    private static ModelFidelityRow Row(SceneElementRef target, ModelFidelityOutcome outcome, string reason,
        string description, ModelFidelityBounds? bounds)
    {
        return new ModelFidelityRow(target, ModelGltfVertexColors.ShadingFeatureId, outcome, reason,
            description + " " + Scope, bounds);
    }
}
