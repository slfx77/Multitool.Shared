// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Double-precision reference evaluation of the layer-stack semantics Shared defines (tests, GLB bakes).</summary>
/// <remarks>
///     <para>
///         Each referenced layer's surface is built from its inputs: an absent role takes Shared's portable default; a
///         texture input is the sample delegate's texel through the input's swizzle; a constant input is its value
///         converted to linear; a base color is tinted, then any input mask's weight multiplies the input's value; a
///         normal is decoded by its encoding with the layer's normal scale applied to X and Y. Evaluation starts from
///         layer 0, applies the blends in order and ends with coverage. Intermediates are doubles and every output
///         component is rounded once to single precision.
///     </para>
///     <para>
///         The sample delegate receives each texture sample and returns its filtered texel as RGBA before swizzle,
///         decoded to linear where the image declares sRGB; it is never called for a constant. The vertex delegate
///         receives each selection and returns, in lanes zero onward, the interpolated stream components it selects
///         after the stream's integer normalization; Shared applies sRGB decoding and scale and reads unselected lanes
///         as one, ignoring whatever the delegate returns there. Only layers that layer 0, a blend or coverage
///         references are evaluated.
///     </para>
/// </remarks>
public static class SceneMaterialLayerStackEvaluator
{
    private const int BaseColorIndex = 0;
    private const int NormalIndex = 4;
    private const int OpacityIndex = 7;
    private const int RoughnessIndex = 8;
    private const int MetalnessIndex = 9;
    private const int OcclusionIndex = 10;
    private const int EmissiveIndex = 11;
    private const int TransmissionIndex = 14;
    private const int HeightIndex = 15;

    /// <summary>
    ///     Shared's portable defaults for absent roles: base color (1, 1, 1, 1), flat normal (0, 0, 1), opacity 1,
    ///     roughness 1, metalness 0, occlusion 1, emissive 0, transmission 0 and height 0.
    /// </summary>
    private static readonly double[] Defaults = [1, 1, 1, 1, 0, 0, 1, 1, 1, 0, 1, 0, 0, 0, 0, 0];

    /// <summary>Evaluates a stack at one surface point.</summary>
    /// <param name="stack">The stack; its blend and coverage layer references must name its layers.</param>
    /// <param name="sample">Returns a texture sample's linear texel before swizzle.</param>
    /// <param name="vertex">Returns a selection's interpolated normalized components in its lanes.</param>
    /// <returns>The evaluated surface.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentException">A blend or the coverage declaration names a missing layer.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A delegate returned a nonfinite component that is used.</exception>
    /// <exception cref="InvalidDataException">
    ///     A used constant has an unknown color space, a normal blend degenerates or an
    ///     output is not a finite single.
    /// </exception>
    public static SceneMaterialLayerSurface Evaluate(SceneMaterialLayerStack stack,
        Func<SceneMaterialLayerSample, Vector4> sample, Func<SceneVertexAttributeSelection, Vector4> vertex)
    {
        ArgumentNullException.ThrowIfNull(stack);
        ArgumentNullException.ThrowIfNull(sample);
        ArgumentNullException.ThrowIfNull(vertex);
        RequireReferences(stack);
        var layers = new double[]?[stack.Layers.Count];
        var accumulated = (double[])Layer(stack, 0, layers, sample, vertex).Clone();
        for (var index = 0; index < stack.Blends.Count; index++)
        {
            var blend = stack.Blends[index];
            var layer = Layer(stack, blend.LayerIndex, layers, sample, vertex);
            var weight = MaskWeight(blend.Mask, sample, vertex);
            for (var channel = 0; channel < blend.Channels.Count; channel++)
            {
                Apply(blend.Channels[channel], accumulated, layer, weight);
            }
        }

        var coverage = accumulated[OpacityIndex];
        if (stack.Opacity is { } opacity)
        {
            var source = Layer(stack, opacity.SourceLayer, layers, sample, vertex)[OpacityIndex];
            var term = opacity.Vertex is { } selection ? Selection(selection, vertex)[0] : 1;
            coverage = Weight(source, term, 1, 1, opacity.Remap, opacity.VertexShift, true);
        }

        return Round(accumulated, coverage);
    }

    /// <summary>The IEC 61966-2-1 sRGB transfer function, encoded to linear, for any finite value.</summary>
    /// <param name="value">The encoded component.</param>
    /// <returns>The linear component.</returns>
    internal static double SrgbToLinear(double value)
    {
        return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
    }

    /// <summary>A constant sample's value converted to linear.</summary>
    /// <param name="declaration">A constant sample.</param>
    /// <returns>Linear RGBA; sRGB converts red, green and blue and leaves alpha.</returns>
    /// <exception cref="InvalidDataException">The sample is a texture or its space is unknown.</exception>
    internal static double[] ConstantValue(SceneMaterialLayerSample declaration)
    {
        var value = declaration.Value ??
                    throw new InvalidDataException("A texture sample has no constant value.");
        return declaration.ValueSpace switch
        {
            SceneColorSpace.Linear => [value.X, value.Y, value.Z, value.W],
            SceneColorSpace.Srgb => [SrgbToLinear(value.X), SrgbToLinear(value.Y), SrgbToLinear(value.Z), value.W],
            _ => throw new InvalidDataException("A constant sample in an unknown color space has no defined value.")
        };
    }

    /// <summary>Decodes a normal value by its encoding and scales its X and Y.</summary>
    /// <param name="value">The input's value after swizzle or constant conversion.</param>
    /// <param name="encoding">The input's normal encoding.</param>
    /// <param name="scale">The layer's normal scale.</param>
    /// <returns>The decoded X, Y and Z.</returns>
    /// <exception cref="InvalidDataException">The encoding is undefined.</exception>
    internal static (double X, double Y, double Z) DecodeNormal(double[] value, SceneNormalEncoding encoding,
        double scale)
    {
        switch (encoding)
        {
            case SceneNormalEncoding.UnsignedXyz:
                return ((2 * value[0] - 1) * scale, (2 * value[1] - 1) * scale, 2 * value[2] - 1);
            case SceneNormalEncoding.UnsignedXyReconstructZ:
            {
                var x = (2 * value[0] - 1) * scale;
                var y = (2 * value[1] - 1) * scale;
                return (x, y, ReconstructZ(x, y));
            }
            case SceneNormalEncoding.SignedXyReconstructZ:
            {
                var x = value[0] * scale;
                var y = value[1] * scale;
                return (x, y, ReconstructZ(x, y));
            }
            default:
                throw new InvalidDataException("The normal encoding is undefined.");
        }
    }

    /// <summary>The Z of a tangent normal from its X and Y: sqrt(1 - clamp(x^2 + y^2, 0, 1)).</summary>
    /// <param name="x">Tangent X.</param>
    /// <param name="y">Tangent Y.</param>
    /// <returns>The nonnegative Z.</returns>
    internal static double ReconstructZ(double x, double y)
    {
        return Math.Sqrt(1 - Math.Clamp(x * x + y * y, 0, 1));
    }

    /// <summary>Rejects layer references outside the stack, which scene validation also reports.</summary>
    /// <param name="stack">The stack.</param>
    /// <exception cref="ArgumentException">A blend or the coverage declaration names a missing layer.</exception>
    private static void RequireReferences(SceneMaterialLayerStack stack)
    {
        var count = stack.Layers.Count;
        if (stack.Blends.Any(blend => blend.LayerIndex >= count) || stack.Opacity?.SourceLayer >= count)
        {
            throw new ArgumentException("A blend or the coverage declaration names a layer the stack lacks.",
                nameof(stack));
        }
    }

    /// <summary>Evaluates one layer's surface once and caches it.</summary>
    /// <param name="stack">The stack.</param>
    /// <param name="index">The layer.</param>
    /// <param name="layers">The per-layer cache.</param>
    /// <param name="sample">The texture sample delegate.</param>
    /// <param name="vertex">The vertex selection delegate.</param>
    /// <returns>The cached surface, which callers must not change.</returns>
    private static double[] Layer(SceneMaterialLayerStack stack, int index, double[]?[] layers,
        Func<SceneMaterialLayerSample, Vector4> sample, Func<SceneVertexAttributeSelection, Vector4> vertex)
    {
        return layers[index] ??= Surface(stack.Layers[index], sample, vertex);
    }

    /// <summary>Builds one layer's surface from its inputs.</summary>
    /// <param name="layer">The layer.</param>
    /// <param name="sample">The texture sample delegate.</param>
    /// <param name="vertex">The vertex selection delegate.</param>
    /// <returns>A new surface.</returns>
    private static double[] Surface(SceneMaterialLayer layer, Func<SceneMaterialLayerSample, Vector4> sample,
        Func<SceneVertexAttributeSelection, Vector4> vertex)
    {
        var surface = (double[])Defaults.Clone();
        for (var index = 0; index < layer.Inputs.Count; index++)
        {
            var input = layer.Inputs[index];
            if (input.Role == SceneMaterialLayerInputRole.Other)
            {
                continue;
            }

            var value = Value(input.Sample, sample);
            if (input.Role == SceneMaterialLayerInputRole.Normal)
            {
                var (x, y, z) = DecodeNormal(value, input.NormalEncoding, layer.NormalScale);
                surface[NormalIndex] = x;
                surface[NormalIndex + 1] = y;
                surface[NormalIndex + 2] = z;
                continue;
            }

            if (input.Role == SceneMaterialLayerInputRole.BaseColor && layer.Tint is { } tint)
            {
                Tint(value, tint, vertex);
            }

            var weight = input.Mask is { } mask ? MaskWeight(mask, sample, vertex) : 1;
            Store(input.Role, value, weight, surface);
        }

        return surface;
    }

    /// <summary>Stores one non-normal input's weighted value in its channel.</summary>
    /// <param name="role">The input's role.</param>
    /// <param name="value">The input's linear value.</param>
    /// <param name="weight">The input mask's weight, or one.</param>
    /// <param name="surface">The layer surface.</param>
    /// <exception cref="InvalidDataException">The role has no channel.</exception>
    private static void Store(SceneMaterialLayerInputRole role, double[] value, double weight, double[] surface)
    {
        switch (role)
        {
            case SceneMaterialLayerInputRole.BaseColor:
                for (var component = 0; component < 3; component++)
                {
                    surface[BaseColorIndex + component] = value[component] * weight;
                }

                surface[BaseColorIndex + 3] = value[3];
                return;
            case SceneMaterialLayerInputRole.Emissive:
                for (var component = 0; component < 3; component++)
                {
                    surface[EmissiveIndex + component] = value[component] * weight;
                }

                return;
            default:
                surface[ScalarIndex(role)] = value[0] * weight;
                return;
        }
    }

    /// <summary>The surface slot of a scalar input role.</summary>
    /// <param name="role">A scalar role.</param>
    /// <returns>The slot.</returns>
    /// <exception cref="InvalidDataException">The role is not scalar.</exception>
    private static int ScalarIndex(SceneMaterialLayerInputRole role)
    {
        return role switch
        {
            SceneMaterialLayerInputRole.Opacity => OpacityIndex,
            SceneMaterialLayerInputRole.Roughness => RoughnessIndex,
            SceneMaterialLayerInputRole.Metalness => MetalnessIndex,
            SceneMaterialLayerInputRole.Occlusion => OcclusionIndex,
            SceneMaterialLayerInputRole.Height => HeightIndex,
            SceneMaterialLayerInputRole.Transmission => TransmissionIndex,
            _ => throw new InvalidDataException("The layer input role has no scalar channel.")
        };
    }

    /// <summary>Tints a base color in place; alpha is unchanged.</summary>
    /// <param name="value">The base color.</param>
    /// <param name="tint">The tint.</param>
    /// <param name="vertex">The vertex selection delegate.</param>
    private static void Tint(double[] value, SceneMaterialLayerTint tint,
        Func<SceneVertexAttributeSelection, Vector4> vertex)
    {
        var color = tint.VertexColor is { } selection
            ? Selection(selection, vertex)
            : [tint.Color.X, tint.Color.Y, tint.Color.Z, tint.Color.W];
        for (var component = 0; component < 3; component++)
        {
            value[component] = tint.Operation == SceneMaterialLayerTintOperation.Multiply
                ? value[component] * color[component]
                : value[component] + (color[component] - value[component]) * color[3];
        }
    }

    /// <summary>Reads a sample's linear value: a texel through its swizzle, or a converted constant.</summary>
    /// <param name="declaration">The sample.</param>
    /// <param name="sample">The texture sample delegate.</param>
    /// <returns>Four linear components.</returns>
    private static double[] Value(SceneMaterialLayerSample declaration,
        Func<SceneMaterialLayerSample, Vector4> sample)
    {
        if (declaration.Swizzle is not { } swizzle)
        {
            return ConstantValue(declaration);
        }

        var texel = swizzle.Evaluate(sample(declaration));
        return [texel.X, texel.Y, texel.Z, texel.W];
    }

    /// <summary>Reads a selection's four lanes: decoded and scaled where selected, one elsewhere.</summary>
    /// <param name="selection">The selection.</param>
    /// <param name="vertex">The vertex selection delegate.</param>
    /// <returns>Four lanes.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A selected lane is nonfinite.</exception>
    private static double[] Selection(SceneVertexAttributeSelection selection,
        Func<SceneVertexAttributeSelection, Vector4> vertex)
    {
        var interpolated = vertex(selection);
        var lanes = new double[4];
        for (var lane = 0; lane < lanes.Length; lane++)
        {
            lanes[lane] = selection.Lane(interpolated, lane);
            if (!double.IsFinite(lanes[lane]))
            {
                throw new ArgumentOutOfRangeException(nameof(vertex), "A selected vertex component is nonfinite.");
            }
        }

        return lanes;
    }

    /// <summary>Evaluates a mask's weight.</summary>
    /// <param name="mask">The mask.</param>
    /// <param name="sample">The texture sample delegate.</param>
    /// <param name="vertex">The vertex selection delegate.</param>
    /// <returns>The weight, clamped to [0, 1] only when the mask saturates.</returns>
    private static double MaskWeight(SceneMaterialLayerMask mask, Func<SceneMaterialLayerSample, Vector4> sample,
        Func<SceneVertexAttributeSelection, Vector4> vertex)
    {
        var texture = mask.Texture is { } map ? Value(map, sample)[0] : 1;
        var term = mask.Vertex is { } selection ? Selection(selection, vertex)[0] : 1;
        var detail = mask.Detail is { } detailMap ? Value(detailMap, sample)[0] : 1;
        return Weight(texture, term, detail, mask.Intensity, mask.Remap, mask.VertexShift, mask.Saturate);
    }

    /// <summary>Composes a mask in its product or vertex-shifted form and applies its window.</summary>
    /// <param name="texture">The texture term.</param>
    /// <param name="vertex">The vertex term.</param>
    /// <param name="detail">The detail term.</param>
    /// <param name="intensity">The texture term's multiplier.</param>
    /// <param name="remap">The final window.</param>
    /// <param name="shift">The vertex window of the shifted form, or null for the product.</param>
    /// <param name="saturate">Whether the windowed weight is clamped to [0, 1].</param>
    /// <returns>The weight.</returns>
    private static double Weight(double texture, double vertex, double detail, double intensity,
        SceneMaterialLayerMaskRemap remap, SceneMaterialLayerMaskRemap? shift, bool saturate)
    {
        var mask = shift is { } window
            ? Math.Clamp(texture * intensity + 2 * Math.Clamp(Window(vertex * detail, window), 0, 1) - 1, 0, 1)
            : texture * vertex * detail * intensity;
        var weight = Window(mask, remap);
        return saturate ? Math.Clamp(weight, 0, 1) : weight;
    }

    /// <summary>Applies a linear window: (value - Low) / Width, unclamped.</summary>
    /// <param name="value">The value.</param>
    /// <param name="window">The window.</param>
    /// <returns>The windowed value.</returns>
    private static double Window(double value, SceneMaterialLayerMaskRemap window)
    {
        return (value - window.Low) / window.Width;
    }

    /// <summary>Applies one channel operation to the accumulation in place.</summary>
    /// <param name="blend">The channel operation.</param>
    /// <param name="accumulated">The accumulated surface.</param>
    /// <param name="layer">The mixed layer's surface.</param>
    /// <param name="weight">The blend weight.</param>
    private static void Apply(SceneMaterialLayerChannelBlend blend, double[] accumulated, double[] layer,
        double weight)
    {
        if (blend.Operation == SceneMaterialLayerBlendOperation.NormalReoriented)
        {
            Reoriented(accumulated, layer, weight);
            return;
        }

        var (start, count) = Components(blend.Channel);
        for (var index = start; index < start + count; index++)
        {
            var result = Operate(blend.Operation, accumulated[index], layer[index], weight, blend.Scale);
            accumulated[index] = blend.ClampResult ? Math.Clamp(result, 0, 1) : result;
        }

        if (blend.Channel == SceneMaterialLayerChannel.Normal)
        {
            accumulated[NormalIndex + 2] = ReconstructZ(accumulated[NormalIndex], accumulated[NormalIndex + 1]);
        }
    }

    /// <summary>The surface slots a scalar operator changes for a channel.</summary>
    /// <param name="channel">The channel.</param>
    /// <returns>The first slot and the slot count: RGB for color, tangent XY for the normal.</returns>
    /// <exception cref="InvalidDataException">The channel is undefined.</exception>
    private static (int Start, int Count) Components(SceneMaterialLayerChannel channel)
    {
        return channel switch
        {
            SceneMaterialLayerChannel.BaseColor => (BaseColorIndex, 3),
            SceneMaterialLayerChannel.Normal => (NormalIndex, 2),
            SceneMaterialLayerChannel.Opacity => (OpacityIndex, 1),
            SceneMaterialLayerChannel.Roughness => (RoughnessIndex, 1),
            SceneMaterialLayerChannel.Metalness => (MetalnessIndex, 1),
            SceneMaterialLayerChannel.Occlusion => (OcclusionIndex, 1),
            SceneMaterialLayerChannel.Emissive => (EmissiveIndex, 3),
            SceneMaterialLayerChannel.Transmission => (TransmissionIndex, 1),
            SceneMaterialLayerChannel.Height => (HeightIndex, 1),
            _ => throw new InvalidDataException("The layer channel is undefined.")
        };
    }

    /// <summary>One scalar operator.</summary>
    /// <param name="operation">The operator.</param>
    /// <param name="accumulated">a.</param>
    /// <param name="layer">L.</param>
    /// <param name="weight">w.</param>
    /// <param name="scale">The Multiply scale s.</param>
    /// <returns>The unclamped result.</returns>
    /// <exception cref="InvalidDataException">The operator is not scalar.</exception>
    private static double Operate(SceneMaterialLayerBlendOperation operation, double accumulated, double layer,
        double weight, double scale)
    {
        return operation switch
        {
            SceneMaterialLayerBlendOperation.Lerp => accumulated + (layer - accumulated) * weight,
            SceneMaterialLayerBlendOperation.LerpSaturated => accumulated +
                                                              (layer - accumulated) * Math.Clamp(weight, 0, 1),
            SceneMaterialLayerBlendOperation.Add => accumulated + layer * weight,
            SceneMaterialLayerBlendOperation.Subtract => accumulated - layer * weight,
            SceneMaterialLayerBlendOperation.Multiply => accumulated + (accumulated * layer * scale - accumulated) *
                weight,
            SceneMaterialLayerBlendOperation.SplitBurnDodge => accumulated +
                                                               (BurnOrDodge(accumulated, layer) - accumulated) * weight,
            _ => throw new InvalidDataException("The layer blend operator is not a scalar operator.")
        };
    }

    /// <summary>The split burn-or-dodge target: clamp(L &lt; 0.5 ? a + L - 1 : a + L, 0, 1).</summary>
    /// <param name="accumulated">a.</param>
    /// <param name="layer">L.</param>
    /// <returns>The clamped target.</returns>
    private static double BurnOrDodge(double accumulated, double layer)
    {
        var sum = accumulated + layer;
        return Math.Clamp(layer < 0.5 ? sum - 1 : sum, 0, 1);
    }

    /// <summary>Reoriented normal mapping of the layer's normal onto the accumulation, stepped by the weight.</summary>
    /// <param name="accumulated">The accumulated surface; its tangent X, Y and Z are replaced.</param>
    /// <param name="layer">The mixed layer's surface.</param>
    /// <param name="weight">The blend weight.</param>
    /// <exception cref="InvalidDataException">A normalization meets a zero or nonfinite vector.</exception>
    private static void Reoriented(double[] accumulated, double[] layer, double weight)
    {
        var bx = accumulated[NormalIndex];
        var by = accumulated[NormalIndex + 1];
        var bz = ReconstructZ(bx, by);
        var lx = layer[NormalIndex];
        var ly = layer[NormalIndex + 1];
        var lz = ReconstructZ(lx, ly);
        var tz = bz + 1;
        var dot = bx * -lx + by * -ly + tz * lz;
        var (rx, ry, rz) = Normalize(bx * dot / tz + lx, by * dot / tz + ly, tz * dot / tz - lz);
        var (nx, ny, _) = Normalize(bx + (rx - bx) * weight, by + (ry - by) * weight, bz + (rz - bz) * weight);
        accumulated[NormalIndex] = nx;
        accumulated[NormalIndex + 1] = ny;
        accumulated[NormalIndex + 2] = ReconstructZ(nx, ny);
    }

    /// <summary>Normalizes a vector.</summary>
    /// <param name="x">X.</param>
    /// <param name="y">Y.</param>
    /// <param name="z">Z.</param>
    /// <returns>The unit vector.</returns>
    /// <exception cref="InvalidDataException">The vector is zero or nonfinite.</exception>
    private static (double X, double Y, double Z) Normalize(double x, double y, double z)
    {
        var length = Math.Sqrt(x * x + y * y + z * z);
        if (!double.IsFinite(length) || length <= 0)
        {
            throw new InvalidDataException("Reoriented normal blending met a zero or nonfinite vector.");
        }

        return (x / length, y / length, z / length);
    }

    /// <summary>Rounds the accumulated surface and coverage once to single precision.</summary>
    /// <param name="surface">The accumulated surface.</param>
    /// <param name="coverage">The coverage.</param>
    /// <returns>The evaluated surface.</returns>
    /// <exception cref="InvalidDataException">A component is not a finite single.</exception>
    private static SceneMaterialLayerSurface Round(double[] surface, double coverage)
    {
        return new SceneMaterialLayerSurface(
            new Vector4(ToFinite(surface[BaseColorIndex]), ToFinite(surface[BaseColorIndex + 1]),
                ToFinite(surface[BaseColorIndex + 2]), ToFinite(surface[BaseColorIndex + 3])),
            new Vector3(ToFinite(surface[NormalIndex]), ToFinite(surface[NormalIndex + 1]),
                ToFinite(surface[NormalIndex + 2])),
            ToFinite(coverage), ToFinite(surface[RoughnessIndex]), ToFinite(surface[MetalnessIndex]),
            ToFinite(surface[OcclusionIndex]),
            new Vector3(ToFinite(surface[EmissiveIndex]), ToFinite(surface[EmissiveIndex + 1]),
                ToFinite(surface[EmissiveIndex + 2])),
            ToFinite(surface[TransmissionIndex]), ToFinite(surface[HeightIndex]));
    }

    /// <summary>Rounds one component, refusing a nonfinite result.</summary>
    /// <param name="value">The double component.</param>
    /// <returns>The single component.</returns>
    /// <exception cref="InvalidDataException">The component is not a finite single.</exception>
    private static float ToFinite(double value)
    {
        if (!double.IsFinite(value))
        {
            throw new InvalidDataException("The layer stack produced a nonfinite component.");
        }

        return SceneBlendTerm.ToSingle(value);
    }
}
