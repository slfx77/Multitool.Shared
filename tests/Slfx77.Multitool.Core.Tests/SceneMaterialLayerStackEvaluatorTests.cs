// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;
using static Slfx77.Multitool.Core.Tests.SceneMaterialLayerStackFixtures;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks the reference evaluator against hand-computed vectors, each beside a near miss that differs.</summary>
/// <remarks>
///     The Starfield expectations transcribe RE-SF1 and its verification (BethesdaMultitool
///     TestOutput/starfield-re-sf1-verify-20261013, binding brief): PositionContrast in float32 with the shader's
///     constants 0.999f and 0.001f, overlay, multiply toward one, the split burn-or-dodge operator, the ColorEmissive
///     factor and raw (unsaturated) weights. Values are dyadic wherever the test claims exactness.
/// </remarks>
public sealed class SceneMaterialLayerStackEvaluatorTests
{
    private static readonly Func<SceneMaterialLayerSample, Vector4> NoTexture =
        _ => throw new InvalidOperationException("This stack samples no texture.");

    private static readonly Func<SceneVertexAttributeSelection, Vector4> NoVertex =
        _ => throw new InvalidOperationException("This stack reads no vertex term.");

    /// <summary>
    ///     Weight 0 returns the accumulator bit for bit and weight 1 returns the layer; alpha stays layer 0's; a blend
    ///     listing only BaseColor leaves roughness unchanged while listing Roughness changes it.
    /// </summary>
    [Fact]
    public void WeightZeroKeepsTheAccumulatorAndOneTakesTheLayer()
    {
        var lower = Layer(Input(SceneMaterialLayerInputRole.BaseColor, Linear(0.25f, 0.5f, 0.75f, 0.5f)),
            Input(SceneMaterialLayerInputRole.Roughness, Linear(0.8f)));
        var upper = Layer(Input(SceneMaterialLayerInputRole.BaseColor, Linear(1, 0, 0.5f)),
            Input(SceneMaterialLayerInputRole.Roughness, Linear(0.2f)));

        // <summary>Evaluates the captured lower and upper layers with the requested maskless intensity and explicit channel blend list.</summary>
        // <param name="intensity">The blend intensity.</param>
        // <param name="channels">The channels allowed to change.</param>
        // <returns>The evaluated surface with texture and vertex reads forbidden by the fixture callbacks.</returns>
        SceneMaterialLayerSurface Evaluate(float intensity, params SceneMaterialLayerChannelBlend[] channels)
        {
            return SceneMaterialLayerStackEvaluator.Evaluate(Stack([lower, upper], Blend(1, Maskless(intensity),
                channels)), NoTexture, NoVertex);
        }

        var kept = Evaluate(0, Channel(SceneMaterialLayerChannel.BaseColor));
        Assert.Equal(Bits(new Vector4(0.25f, 0.5f, 0.75f, 0.5f)), Bits(kept.BaseColor));
        Assert.Equal(BitConverter.SingleToInt32Bits(0.8f), BitConverter.SingleToInt32Bits(kept.Roughness));
        var taken = Evaluate(1, Channel(SceneMaterialLayerChannel.BaseColor));
        Assert.Equal(new Vector4(1, 0, 0.5f, 0.5f), taken.BaseColor);
        Assert.Equal(0.8f, taken.Roughness);
        var both = Evaluate(1, Channel(SceneMaterialLayerChannel.BaseColor),
            Channel(SceneMaterialLayerChannel.Roughness));
        Assert.Equal(0.2f, both.Roughness);
    }

    /// <summary>
    ///     Weights are raw unless an operator or the mask saturates them: at intensity 2 (a = 0.25, L = 0.75) Lerp
    ///     extrapolates to 1.25, LerpSaturated stops at 0.75, Add gives 1.75, Multiply 0.125 (0.1875 at weight 1),
    ///     SplitBurnDodge 1.75 (1.0) and Subtract -1.25 (-0.5); a saturating mask makes Add 1.0 and Multiply 0.1875.
    ///     So "saturate every weight", which the RE-SF1 verifier refuted, is a near miss here too; the reoriented
    ///     normal's raw weight is checked with the normal operators.
    /// </summary>
    [Fact]
    public void WeightsAreRawUnlessSaturated()
    {
        // <summary>Blends roughness from 0.25 to 0.75 with intensity two under the chosen operation and mask saturation setting.</summary>
        // <param name="operation">The roughness blend operation to compare.</param>
        // <param name="saturate">Whether the mask clamps its weight.</param>
        // <returns>The evaluated roughness, including any permitted extrapolation.</returns>
        float Mixed(SceneMaterialLayerBlendOperation operation, bool saturate)
        {
            var mask = new SceneMaterialLayerMask(2, SceneMaterialLayerMaskRemap.Identity) { Saturate = saturate };
            var stack = Stack([
                    Layer(Input(SceneMaterialLayerInputRole.Roughness, Linear(0.25f))),
                    Layer(Input(SceneMaterialLayerInputRole.Roughness, Linear(0.75f)))
                ],
                Blend(1, mask, Channel(SceneMaterialLayerChannel.Roughness, operation)));
            return SceneMaterialLayerStackEvaluator.Evaluate(stack, NoTexture, NoVertex).Roughness;
        }

        Assert.Equal(1.25f, Mixed(SceneMaterialLayerBlendOperation.Lerp, false));
        Assert.Equal(0.75f, Mixed(SceneMaterialLayerBlendOperation.LerpSaturated, false));
        Assert.Equal(1.75f, Mixed(SceneMaterialLayerBlendOperation.Add, false));
        Assert.Equal(1f, Mixed(SceneMaterialLayerBlendOperation.Add, true));
        Assert.Equal(0.75f, Mixed(SceneMaterialLayerBlendOperation.Lerp, true));
        Assert.Equal(0.125f, Mixed(SceneMaterialLayerBlendOperation.Multiply, false));
        Assert.Equal(0.1875f, Mixed(SceneMaterialLayerBlendOperation.Multiply, true));
        Assert.Equal(1.75f, Mixed(SceneMaterialLayerBlendOperation.SplitBurnDodge, false));
        Assert.Equal(-1.25f, Mixed(SceneMaterialLayerBlendOperation.Subtract, false));
    }

    /// <summary>
    ///     On a flat base at weight 0.5, the XY lerp gives x = 0.3 with Z re-derived (not renormalized: a normalized 3D
    ///     lerp would give 0.3162) while reoriented normal mapping gives 0.3162; on the tilted pair (0.6, 0) and (0, 0.6)
    ///     at weight 1 the XY lerp takes the layer (0, 0.6, 0.8) while reoriented mapping composes the tilts to
    ///     (0.48, 0.6, 0.64). Reoriented mapping takes the raw weight: at weight 2 the same pair gives
    ///     (0.36, 1.2) / sqrt(1.8) with Z re-derived, where a saturated weight would repeat (0.48, 0.6, 0.64).
    /// </summary>
    [Fact]
    public void ReorientedNormalsDifferFromTheXyLerp()
    {
        var flat = Layer(Input(SceneMaterialLayerInputRole.Normal, Linear(0.5f, 0.5f, 1)));
        var signed = Layer(Input(SceneMaterialLayerInputRole.Normal, Texture(1)) with
        {
            NormalEncoding = SceneNormalEncoding.SignedXyReconstructZ
        });
        var texel = Texels((1, new Vector4(0.6f, 0, 0, 1)));

        // <summary>Evaluates one normal-channel blend over the two supplied layers using the requested weight and texture sampler.</summary>
        // <param name="lower">The accumulated base normal layer.</param>
        // <param name="upper">The added normal layer.</param>
        // <param name="weight">The raw maskless blend intensity.</param>
        // <param name="operation">The normal blend operation.</param>
        // <param name="sample">The fixture texture sampler.</param>
        // <returns>The resulting tangent-space normal.</returns>
        Vector3 MixNormals(SceneMaterialLayer lower, SceneMaterialLayer upper, float weight,
            SceneMaterialLayerBlendOperation operation, Func<SceneMaterialLayerSample, Vector4> sample)
        {
            return SceneMaterialLayerStackEvaluator.Evaluate(Stack([lower, upper],
                    Blend(1, Maskless(weight), Channel(SceneMaterialLayerChannel.Normal, operation))), sample,
                NoVertex).TangentNormal;
        }

        var lerp = MixNormals(flat, signed, 0.5f, SceneMaterialLayerBlendOperation.Lerp, texel);
        Near(new Vector3(0.3f, 0, (float)Math.Sqrt(0.91)), lerp);
        var reoriented = MixNormals(flat, signed, 0.5f, SceneMaterialLayerBlendOperation.NormalReoriented, texel);
        Near(new Vector3((float)(0.3 / Math.Sqrt(0.9)), 0, (float)Math.Sqrt(0.9)), reoriented);
        Assert.True(Math.Abs(lerp.X - reoriented.X) > 0.01f);

        var right = Layer(Input(SceneMaterialLayerInputRole.Normal, Linear(0.6f)) with
        {
            NormalEncoding = SceneNormalEncoding.SignedXyReconstructZ
        });
        var up = Layer(Input(SceneMaterialLayerInputRole.Normal, Linear(0, 0.6f)) with
        {
            NormalEncoding = SceneNormalEncoding.SignedXyReconstructZ
        });
        Near(new Vector3(0, 0.6f, 0.8f), MixNormals(right, up, 1, SceneMaterialLayerBlendOperation.Lerp, NoTexture));
        Near(new Vector3(0.48f, 0.6f, 0.64f),
            MixNormals(right, up, 1, SceneMaterialLayerBlendOperation.NormalReoriented, NoTexture));
        Near(new Vector3((float)(0.36 / Math.Sqrt(1.8)), (float)(1.2 / Math.Sqrt(1.8)), (float)Math.Sqrt(0.128)),
            MixNormals(right, up, 2, SceneMaterialLayerBlendOperation.NormalReoriented, NoTexture));
    }

    /// <summary>
    ///     The same value decodes differently by encoding: Starfield's 0.502 flat-normal replacement is nearly flat read
    ///     as unsigned (x = 0.004) but tilted near 45 degrees read as signed (x = 0.502), so a constant and an SNORM
    ///     texture in one material each need their own encoding.
    /// </summary>
    [Fact]
    public void NormalEncodingsDecodeTheSameValueDifferently()
    {
        // <summary>Decodes the same constant 0.502 XY normal sample using the requested normal encoding.</summary>
        // <param name="encoding">The signed or unsigned interpretation to compare.</param>
        // <returns>The tangent-space normal from the single-layer stack.</returns>
        Vector3 Decode(SceneNormalEncoding encoding)
        {
            var layer = Layer(Input(SceneMaterialLayerInputRole.Normal, Linear(0.502f, 0.502f)) with
            {
                NormalEncoding = encoding
            });
            return SceneMaterialLayerStackEvaluator.Evaluate(Stack([layer]), NoTexture, NoVertex).TangentNormal;
        }

        var unsignedX = 2 * (double)0.502f - 1;
        var signedX = (double)0.502f;
        Near(new Vector3((float)unsignedX, (float)unsignedX, (float)Math.Sqrt(1 - 2 * unsignedX * unsignedX)),
            Decode(SceneNormalEncoding.UnsignedXyReconstructZ));
        Near(new Vector3((float)signedX, (float)signedX, (float)Math.Sqrt(1 - 2 * signedX * signedX)),
            Decode(SceneNormalEncoding.SignedXyReconstructZ));
        Assert.True(Decode(SceneNormalEncoding.UnsignedXyReconstructZ).Z > 0.9999f);
        Assert.True(Decode(SceneNormalEncoding.SignedXyReconstructZ).Z < 0.71f);
    }

    /// <summary>
    ///     The layer's normal scale applies to X and Y before Z is rebuilt (RE-SF1: .rg times the intensity, then
    ///     Z = sqrt(1 - sat(x^2 + y^2))). At scale 1.5 both XY encodings give (0.75, 0, 0.6614378); the design's order,
    ///     Z from the unscaled X, would give Z = 0.8660254, and an unscaled decode (0.5, 0, 0.8660254). UnsignedXyz
    ///     scales X and Y and keeps Z = 2v - 1 (0.5, where a scaled Z would be 0.75). A single layer with no blend is
    ///     evaluated, since every Normal-channel blend rebuilds Z itself.
    /// </summary>
    [Fact]
    public void NormalScaleAppliesBeforeZIsRebuilt()
    {
        // <summary>Evaluates one normal input with the selected encoding and a fixed normal scale of 1.5.</summary>
        // <param name="value">The normal sample declaration.</param>
        // <param name="encoding">The encoding that controls decoding and Z reconstruction.</param>
        // <returns>The decoded and scaled tangent-space normal.</returns>
        Vector3 Decode(SceneMaterialLayerSample value, SceneNormalEncoding encoding)
        {
            var layer = new SceneMaterialLayer([
                Input(SceneMaterialLayerInputRole.Normal, value) with
                {
                    NormalEncoding = encoding
                }
            ]) { NormalScale = 1.5f };
            return SceneMaterialLayerStackEvaluator.Evaluate(Stack([layer]), NoTexture, NoVertex).TangentNormal;
        }

        var rebuilt = new Vector3(0.75f, 0, (float)Math.Sqrt(0.4375));
        Near(rebuilt, Decode(Linear(0.5f), SceneNormalEncoding.SignedXyReconstructZ));
        Near(rebuilt, Decode(Linear(0.75f, 0.5f), SceneNormalEncoding.UnsignedXyReconstructZ));
        Assert.Equal(new Vector3(0.75f, 0, 0.5f), Decode(Linear(0.75f, 0.5f, 0.75f), SceneNormalEncoding.UnsignedXyz));
    }

    /// <summary>At m = 0.25 the window (0.125, width 0.25) gives weight 0.5 where the identity window gives 0.25.</summary>
    [Fact]
    public void RemapWindowDiffersFromTheIdentity()
    {
        // <summary>Evaluates a black-to-white base-color blend so its red component exposes the supplied mask weight.</summary>
        // <param name="mask">The intensity and remap declaration to compare.</param>
        // <returns>The evaluated red component used as the effective blend weight.</returns>
        float Weight(SceneMaterialLayerMask mask)
        {
            return SceneMaterialLayerStackEvaluator.Evaluate(Stack([ColorLayer(0, 0, 0), ColorLayer(1, 1, 1)],
                Blend(1, mask, Channel(SceneMaterialLayerChannel.BaseColor))), NoTexture, NoVertex).BaseColor.X;
        }

        Assert.Equal(0.5f, Weight(new SceneMaterialLayerMask(0.25f, new SceneMaterialLayerMaskRemap(0.125f, 0.25f))));
        Assert.Equal(0.25f, Weight(Maskless(0.25f)));
        Assert.Equal(0.75f, Weight(Maskless(0.75f)));
    }

    /// <summary>
    ///     Starfield's ColorEmissive blender scales layer 0's albedo and emissive by f = 1 + (T - 1) I without mixing a
    ///     layer: T = 0.5 and I = 0.75 give f = 0.625 on both, and the same mask without a texture gives f = 1, as the
    ///     shader's absent mask does. Controls: the same mask with the identity window gives f = T I (0.375), so the
    ///     0.625 comes from the declared window and not from the mask's rule, and the same blender declared as a blend
    ///     on a missing layer 1 is refused.
    /// </summary>
    [Fact]
    public void ColorEmissiveMasksAlbedoAndEmissiveWithoutMixingALayer()
    {
        const float intensity = 0.75f;
        var window = new SceneMaterialLayerMaskRemap(intensity - 1, 1);

        // <summary>Applies one ColorEmissive mask to both base color and emissive with fixed intensity 0.75 and the fixture texture sample.</summary>
        // <param name="texture">The mask texture declaration, or null to test the absent-texture rule.</param>
        // <param name="remap">The mask window to apply.</param>
        // <returns>The evaluated single-layer surface.</returns>
        SceneMaterialLayerSurface Masked(SceneMaterialLayerSample? texture, SceneMaterialLayerMaskRemap remap)
        {
            var mask = new SceneMaterialLayerMask(intensity, remap)
            {
                Texture = texture,
                Rule = Rule("test.engine.blender/ColorEmissiveMask")
            };
            var layer = Layer(
                Input(SceneMaterialLayerInputRole.BaseColor, Linear(0.5f, 0.25f, 1)) with { Mask = mask },
                Input(SceneMaterialLayerInputRole.Emissive, Linear(1, 0.5f, 0.25f)) with { Mask = mask });
            return SceneMaterialLayerStackEvaluator.Evaluate(Stack([layer]),
                Texels((1, new Vector4(0.5f, 0.9f, 0.9f, 0.9f))), NoVertex);
        }

        var f = 1 + (0.5f - 1) * intensity;
        Assert.Equal(0.625f, f);
        var surface = Masked(Texture(1, Select(SceneTextureChannel.Red)), window);
        Assert.Equal(new Vector4(0.5f * f, 0.25f * f, f, 1), surface.BaseColor);
        Assert.Equal(new Vector3(f, 0.5f * f, 0.25f * f), surface.Emissive);
        var product = Masked(Texture(1, Select(SceneTextureChannel.Red)), SceneMaterialLayerMaskRemap.Identity);
        Assert.Equal(new Vector3(0.375f, 0.1875f, 0.09375f), product.Emissive);
        var absent = Masked(null, window);
        Assert.Equal(new Vector4(0.5f, 0.25f, 1, 1), absent.BaseColor);
        Assert.Equal(new Vector3(1, 0.5f, 0.25f), absent.Emissive);
        var unmasked = Layer(Input(SceneMaterialLayerInputRole.Emissive, Linear(1, 0.5f, 0.25f)));
        Assert.Throws<ArgumentException>(() => SceneMaterialLayerStackEvaluator.Evaluate(
            Stack([unmasked], Blend(1, Maskless(), Channel(SceneMaterialLayerChannel.Emissive))), NoTexture,
            NoVertex));
    }

    /// <summary>A maskless blend weighs by its windowed intensity alone.</summary>
    [Fact]
    public void MasklessBlendWeighsByIntensity()
    {
        var surface = SceneMaterialLayerStackEvaluator.Evaluate(Stack([ColorLayer(0, 0, 0), ColorLayer(1, 1, 1)],
            Blend(1, Maskless(0.75f), Channel(SceneMaterialLayerChannel.BaseColor))), NoTexture, NoVertex);
        Assert.Equal(new Vector4(0.75f, 0.75f, 0.75f, 1), surface.BaseColor);
    }

    /// <summary>
    ///     A vertex-only mask reads its raw selected lane times the selection scale, 0.25 x 2 = 0.5, ignoring the lanes
    ///     it does not select; the same selection declared sRGB-decoded reads lin(0.25) x 2 instead. Decoding applies
    ///     to stream components 0 to 2 only: the decoded selection of component 3 still reads 0.5, where a decode that
    ///     ignored the first component would give lin(0.25) x 2 = 0.1018.
    /// </summary>
    [Fact]
    public void VertexOnlyMaskReadsTheRawScaledChannel()
    {
        // <summary>Evaluates a vertex-only mask with one selected lane scaled by two and the requested sRGB decoding declaration.</summary>
        // <param name="first">The original stream component selected by the mask.</param>
        // <param name="decode">Whether color components are declared sRGB-decoded.</param>
        // <returns>The red result of a black-to-white blend, exposing the effective mask weight.</returns>
        float Weight(int first, bool decode)
        {
            var mask = new SceneMaterialLayerMask(1, SceneMaterialLayerMaskRemap.Identity)
            {
                Vertex = new SceneVertexAttributeSelection(ColorStream, first, 1, 2) { DecodeSrgb = decode }
            };
            return SceneMaterialLayerStackEvaluator.Evaluate(Stack([ColorLayer(0, 0, 0), ColorLayer(1, 1, 1)],
                    Blend(1, mask, Channel(SceneMaterialLayerChannel.BaseColor))), NoTexture,
                _ => new Vector4(0.25f, 9, 9, 9)).BaseColor.X;
        }

        Assert.Equal(0.5f, Weight(1, false));
        Assert.Equal((float)(2 * Math.Pow((0.25 + 0.055) / 1.055, 2.4)), Weight(1, true));
        Assert.Equal(0.5f, Weight(3, true));
    }

    /// <summary>
    ///     PositionContrast with its vertex term is the saturating shifted mask with the vertex window (lo, r) and the
    ///     contrast window (lo2, r2): every case matches the float32 transcription of the verified shader rule within
    ///     1e-4, including position 1, where the shader gives 0.974, and an interior weight (0.625).
    /// </summary>
    /// <param name="position">The blender position.</param>
    /// <param name="contrast">The blender contrast.</param>
    /// <param name="vertex">The raw vertex channel.</param>
    /// <param name="mask">The mask texel.</param>
    [Theory]
    [InlineData(0.635f, 0.765f, 0.0f, 0.6f)]
    [InlineData(0.635f, 0.765f, 0.5f, 0.6f)]
    [InlineData(0.635f, 0.765f, 0.65f, 0.6f)]
    [InlineData(0.635f, 0.765f, 0.8f, 0.6f)]
    [InlineData(0.635f, 0.765f, 1.0f, 0.6f)]
    [InlineData(1.0f, 0.5f, 1.0f, 0.0f)]
    [InlineData(0.4f, 0.5f, 0.3f, 0.7f)]
    [InlineData(0.25f, 0.0f, 0.75f, 0.3f)]
    public void PositionContrastMatchesTheShaderRule(float position, float contrast, float vertex, float mask)
    {
        Assert.Equal(PositionContrast(mask, vertex, position, contrast),
            PositionContrastWeight(position, contrast, vertex, mask, true), 1e-4);
    }

    /// <summary>
    ///     RE-SF1's retail example (position 0.635, contrast 0.765, mask 0.6) gives 0 at the vertex values 0 and 0.5 and
    ///     1 at 0.8 and 1, because the vertex term shifts the mask. Controls at 0.8, where the read rule gives 1: the
    ///     plain-window near miss the verified report refutes (the contrast window applied to the product m v without
    ///     the vertex shift) gives 0.22, and its "vertex multiplies the mask" near miss, PositionContrast(m v, 0.5),
    ///     declared as the product form with the folded window, gives 0.
    /// </summary>
    [Fact]
    public void PositionContrastShiftsTheMaskByTheVertexTerm()
    {
        Assert.Equal(0f, PositionContrastWeight(0.635f, 0.765f, 0, 0.6f, true));
        Assert.Equal(0f, PositionContrastWeight(0.635f, 0.765f, 0.5f, 0.6f, true));
        Assert.Equal(1f, PositionContrastWeight(0.635f, 0.765f, 0.8f, 0.6f, true));
        Assert.Equal(1f, PositionContrastWeight(0.635f, 0.765f, 1, 0.6f, true));
        var (low, range, low2, range2) = PositionContrastWindows(0.635f, 0.765f);
        var product = PositionContrastWeight(0.635f, 0.765f, 0.8f, 0.6f, false);
        Assert.Equal(Math.Clamp((0.6 * 0.8 - low2) / range2, 0, 1), product, 1e-4);
        Assert.True(product < 0.25f);

        var shift = 2 * Math.Clamp((0.5 - low) / range, 0, 1) - 1;
        var multiplied = new SceneMaterialLayerMask(1, new SceneMaterialLayerMaskRemap((float)(low2 - shift), range2))
        {
            Texture = Texture(1, Select(SceneTextureChannel.Red)),
            Vertex = new SceneVertexAttributeSelection(ColorStream, 0, 1),
            Saturate = true
        };
        var multiplicative = SceneMaterialLayerStackEvaluator.Evaluate(
            Stack([ColorLayer(0, 0, 0), ColorLayer(1, 1, 1)],
                Blend(1, multiplied, Channel(SceneMaterialLayerChannel.BaseColor))),
            Texels((1, new Vector4(0.6f, 0, 0, 1))), _ => new Vector4(0.8f, 0, 0, 0)).BaseColor.X;
        Assert.Equal(PositionContrast(0.6f * 0.8f, 0.5f, 0.635f, 0.765f), multiplicative, 1e-4);
        Assert.Equal(0f, multiplicative);
    }

    /// <summary>
    ///     In the shifted form the detail texel multiplies the vertex term and the intensity multiplies the mask texel
    ///     (RE-SF1, verified: t = V D, m = T I). With detail 0.75 the retail example at vertex 0.8 gives 0.2656, where
    ///     ignoring the detail gives 1 and moving it onto the mask texel 0.978. At intensity 1.5 the interior case
    ///     (p 0.4, c 0.5, mask 0.5, vertex 0.3) gives 0.75, where dropping the intensity gives 0.125 and exchanging it
    ///     with the detail term 1. Mask 0.4 at intensity 1.5 with detail 0.75 and vertex 0.8 gives 0.2656 and catches
    ///     all four mistakes at once (1, 0, 0.978 and 1). The product form multiplies all four terms: T 0.5, V 0.5,
    ///     D 0.5 and intensity 2 give 0.25, and 0.5 without the detail term.
    /// </summary>
    [Fact]
    public void DetailAndIntensityEnterTheMask()
    {
        Assert.Equal(PositionContrast(0.6f, 0.8f * 0.75f, 0.635f, 0.765f),
            PositionContrastWeight(0.635f, 0.765f, 0.8f, 0.6f, true, detail: 0.75f), 1e-4);
        Assert.Equal(PositionContrast(0.5f * 1.5f, 0.3f, 0.4f, 0.5f),
            PositionContrastWeight(0.4f, 0.5f, 0.3f, 0.5f, true, 1.5f), 1e-4);
        Assert.Equal(PositionContrast(0.4f * 1.5f, 0.8f * 0.75f, 0.635f, 0.765f),
            PositionContrastWeight(0.635f, 0.765f, 0.8f, 0.4f, true, 1.5f, 0.75f), 1e-4);

        var product = new SceneMaterialLayerMask(2, SceneMaterialLayerMaskRemap.Identity)
        {
            Texture = Texture(1, Select(SceneTextureChannel.Red)),
            Vertex = new SceneVertexAttributeSelection(ColorStream, 0, 1),
            Detail = Texture(2, Select(SceneTextureChannel.Red))
        };
        var weight = SceneMaterialLayerStackEvaluator.Evaluate(Stack([ColorLayer(0, 0, 0), ColorLayer(1, 1, 1)],
                Blend(1, product, Channel(SceneMaterialLayerChannel.BaseColor))),
            Texels((1, new Vector4(0.5f, 0, 0, 1)), (2, new Vector4(0.5f, 0, 0, 1))),
            _ => new Vector4(0.5f, 0, 0, 0)).BaseColor.X;
        Assert.Equal(0.25f, weight);
    }

    /// <summary>
    ///     The window keeps the shader's width: at position 1 the vertex window is [0.999f, 0.999f + 0.001f], and a
    ///     width recomputed from single-precision bounds (1.0f - 0.999f) gives weight 1.0 where the shader gives 0.974.
    /// </summary>
    [Fact]
    public void WindowWidthIsNotRecomputedFromRoundedBounds()
    {
        var (low, range, low2, range2) = PositionContrastWindows(1, 0.5f);

        // <summary>Evaluates the captured PositionContrast window lows with supplied widths, a zero texture sample and unit vertex sample.</summary>
        // <param name="width">The vertex-shift window width.</param>
        // <param name="width2">The final mask remap width.</param>
        // <returns>The saturated mask weight exposed through the red blend result.</returns>
        float Weight(float width, float width2)
        {
            var declared = new SceneMaterialLayerMask(1, new SceneMaterialLayerMaskRemap(low2, width2))
            {
                Texture = SceneMaterialLayerSample.Constant(Vector4.Zero, SceneColorSpace.Linear),
                Vertex = new SceneVertexAttributeSelection(ColorStream, 0, 1),
                VertexShift = new SceneMaterialLayerMaskRemap(low, width),
                Saturate = true
            };
            return SceneMaterialLayerStackEvaluator.Evaluate(Stack([ColorLayer(0, 0, 0), ColorLayer(1, 1, 1)],
                    Blend(1, declared, Channel(SceneMaterialLayerChannel.BaseColor))), NoTexture,
                _ => Vector4.One).BaseColor.X;
        }

        var shader = PositionContrast(0, 1, 1, 0.5f);
        Assert.Equal(shader, Weight(range, range2), 1e-4);
        Assert.True(shader < 0.98f);
        var high = low + range;
        var high2 = low2 + range2;
        Assert.Equal(1f, high);
        Assert.Equal(1f, high2);
        Assert.Equal(1f, Weight(high - low, high2 - low2));
    }

    /// <summary>
    ///     Without its vertex term PositionContrast reads t = 0.5, which folds into the saturating product mask's window:
    ///     the folded window matches the float32 transcription at every mask value.
    /// </summary>
    /// <param name="mask">The mask texel.</param>
    [Theory]
    [InlineData(0.0f)]
    [InlineData(0.25f)]
    [InlineData(0.5f)]
    [InlineData(0.75f)]
    [InlineData(0.9f)]
    [InlineData(1.0f)]
    public void PositionContrastWithoutVertexFoldsIntoTheWindow(float mask)
    {
        const float position = 0.635f;
        const float contrast = 0.765f;
        var (low, range, low2, range2) = PositionContrastWindows(position, contrast);
        var shift = 2 * Math.Clamp((0.5 - low) / range, 0, 1) - 1;
        var folded = new SceneMaterialLayerMask(1, new SceneMaterialLayerMaskRemap((float)(low2 - shift), range2))
        {
            Texture = Texture(1, Select(SceneTextureChannel.Red)),
            Saturate = true
        };
        var weight = SceneMaterialLayerStackEvaluator.Evaluate(Stack([ColorLayer(0, 0, 0), ColorLayer(1, 1, 1)],
                Blend(1, folded, Channel(SceneMaterialLayerChannel.BaseColor))),
            Texels((1, new Vector4(mask, 0, 0, 1))), NoVertex).BaseColor.X;
        Assert.Equal(PositionContrast(mask, 0.5f, position, contrast), weight, 1e-4);
    }

    /// <summary>
    ///     Multiply with scale 2 and the result clamp is the shader's overlay sat(2 b (0.5 + w (l - 0.5))), and Multiply
    ///     with scale 1 is its multiply toward one b (1 + w (l - 1)); without the clamp the overlay's 1.3125 survives.
    /// </summary>
    [Fact]
    public void OverlayAndMultiplyAreScaledMultiply()
    {
        Assert.Equal(Overlay(0.5, 0.75, 0.5), Mix(0.5f, 0.75f, 0.5f, SceneMaterialLayerBlendOperation.Multiply, 2,
            true));
        Assert.Equal(0.625f, Mix(0.5f, 0.75f, 0.5f, SceneMaterialLayerBlendOperation.Multiply, 2, true));
        Assert.Equal(1f, Mix(0.75f, 0.875f, 1, SceneMaterialLayerBlendOperation.Multiply, 2, true));
        Assert.Equal(1f, Overlay(0.75, 0.875, 1));
        Assert.Equal(1.3125f, Mix(0.75f, 0.875f, 1, SceneMaterialLayerBlendOperation.Multiply, 2));
        Assert.Equal(0.375f, Mix(0.5f, 0.5f, 0.5f, SceneMaterialLayerBlendOperation.Multiply));
        Assert.Equal((float)(0.5 * (1 + 0.5 * (0.5 - 1))), Mix(0.5f, 0.5f, 0.5f,
            SceneMaterialLayerBlendOperation.Multiply));
    }

    /// <summary>
    ///     The shader's eighth operator burns below one half and dodges from one half. Shared has no linear-light
    ///     operator, so its near miss sat(b + 2l - 1) is stated rather than evaluated: it would give 0.25 at
    ///     (0.75, 0.25) and 0.75 at (0.25, 0.75), where the first and fourth checks require 0 and 1.
    /// </summary>
    [Fact]
    public void SplitBurnDodgeSwitchesAtOneHalf()
    {
        const SceneMaterialLayerBlendOperation operation = SceneMaterialLayerBlendOperation.SplitBurnDodge;
        Assert.Equal(0f, Mix(0.75f, 0.25f, 1, operation));
        Assert.Equal(1f, Mix(0.75f, 0.5f, 1, operation));
        Assert.Equal(0.375f, Mix(0.75f, 0.25f, 0.5f, operation));
        Assert.Equal(1f, Mix(0.25f, 0.75f, 1, operation));
        Assert.Equal(0f, Mix(0.25f, 0.375f, 1, operation));
    }

    /// <summary>Add and Subtract are unclamped unless the channel blend clamps its result.</summary>
    [Fact]
    public void AddAndSubtractClampOnlyWhenDeclared()
    {
        Assert.Equal(1.25f, Mix(0.75f, 0.5f, 1, SceneMaterialLayerBlendOperation.Add));
        Assert.Equal(1f, Mix(0.75f, 0.5f, 1, SceneMaterialLayerBlendOperation.Add, clamp: true));
        Assert.Equal(-0.25f, Mix(0.25f, 0.5f, 1, SceneMaterialLayerBlendOperation.Subtract));
        Assert.Equal(0f, Mix(0.25f, 0.5f, 1, SceneMaterialLayerBlendOperation.Subtract, clamp: true));
    }

    /// <summary>
    ///     Each channel mixes the slot its input role stores and no other: Lerp at weight 0.5 from 0.25 to 0.75 gives
    ///     exactly 0.5 (emissive (0.25, 0.5, 0.125) to (0.75, 1, 0.625) gives (0.5, 0.75, 0.375)), and every other
    ///     field keeps its documented default. Mixed toward a layer that lacks the role, the channel moves halfway to
    ///     that role's default (given per row), which pins the defaults inside a blend. The Opacity row is the
    ///     LayeredEffect path, with no coverage declaration; with one, coverage replaces the accumulated channel and
    ///     reads layer 0's 0.25 instead.
    /// </summary>
    /// <param name="channel">The blended channel.</param>
    /// <param name="role">The input role that stores it, named per row: the two enumerations number differently.</param>
    /// <param name="absent">The role's documented default, which a layer without the input supplies.</param>
    [Theory]
    [InlineData(SceneMaterialLayerChannel.Opacity, SceneMaterialLayerInputRole.Opacity, 1f)]
    [InlineData(SceneMaterialLayerChannel.Roughness, SceneMaterialLayerInputRole.Roughness, 1f)]
    [InlineData(SceneMaterialLayerChannel.Metalness, SceneMaterialLayerInputRole.Metalness, 0f)]
    [InlineData(SceneMaterialLayerChannel.Occlusion, SceneMaterialLayerInputRole.Occlusion, 1f)]
    [InlineData(SceneMaterialLayerChannel.Emissive, SceneMaterialLayerInputRole.Emissive, 0f)]
    [InlineData(SceneMaterialLayerChannel.Transmission, SceneMaterialLayerInputRole.Transmission, 0f)]
    [InlineData(SceneMaterialLayerChannel.Height, SceneMaterialLayerInputRole.Height, 0f)]
    public void EachChannelMixesItsOwnSlot(SceneMaterialLayerChannel channel, SceneMaterialLayerInputRole role,
        float absent)
    {
        var emissive = channel == SceneMaterialLayerChannel.Emissive;
        var lowerColor = new Vector3(0.25f, 0.5f, 0.125f);
        var lower = Layer(Input(role, emissive ? Linear(lowerColor.X, lowerColor.Y, lowerColor.Z) : Linear(0.25f)));
        var upper = Layer(Input(role, emissive ? Linear(0.75f, 1, 0.625f) : Linear(0.75f)));

        // <summary>Blends the selected channel halfway from the captured lower layer toward the supplied cover, with optional explicit coverage.</summary>
        // <param name="cover">The upper layer, possibly lacking the selected role.</param>
        // <param name="coverage">The optional source-layer opacity declaration.</param>
        // <returns>The evaluated surface used to compare channel defaults and coverage precedence.</returns>
        SceneMaterialLayerSurface Mixed(SceneMaterialLayer cover, SceneMaterialLayerOpacity? coverage = null)
        {
            return SceneMaterialLayerStackEvaluator.Evaluate(new SceneMaterialLayerStack([lower, cover],
                [Blend(1, Maskless(0.5f), Channel(channel))], Rule(), coverage), NoTexture, NoVertex);
        }

        // <summary>Builds the literal expected surface by replacing only the selected scalar or emissive channel in the fixture defaults.</summary>
        // <param name="scalar">The expected value for scalar channels.</param>
        // <param name="color">The expected emissive vector.</param>
        // <returns>The independent expected surface for the currently selected theory channel.</returns>
        SceneMaterialLayerSurface Expected(float scalar, Vector3 color)
        {
            var defaults = new SceneMaterialLayerSurface(Vector4.One, Vector3.UnitZ, 1, 1, 0, 1, Vector3.Zero, 0, 0);
            return channel switch
            {
                SceneMaterialLayerChannel.Opacity => defaults with { Opacity = scalar },
                SceneMaterialLayerChannel.Roughness => defaults with { Roughness = scalar },
                SceneMaterialLayerChannel.Metalness => defaults with { Metalness = scalar },
                SceneMaterialLayerChannel.Occlusion => defaults with { Occlusion = scalar },
                SceneMaterialLayerChannel.Emissive => defaults with { Emissive = color },
                SceneMaterialLayerChannel.Transmission => defaults with { Transmission = scalar },
                SceneMaterialLayerChannel.Height => defaults with { Height = scalar },
                _ => throw new InvalidOperationException("The theory lists no other channel.")
            };
        }

        Assert.Equal(Expected(0.5f, new Vector3(0.5f, 0.75f, 0.375f)), Mixed(upper));
        Assert.Equal(Expected(0.25f + (absent - 0.25f) * 0.5f, lowerColor + (new Vector3(absent) - lowerColor) * 0.5f),
            Mixed(Layer()));
        if (channel == SceneMaterialLayerChannel.Opacity)
        {
            Assert.Equal(0.25f, Mixed(upper, new SceneMaterialLayerOpacity(0, Rule())).Opacity);
        }
    }

    /// <summary>
    ///     A vertex tint declared sRGB-decoded linearizes its color lanes but not its alpha; undeclared it reads raw. A
    ///     constant Lerp tint interpolates by its alpha and leaves the base alpha. A decoded Lerp vertex tint over
    ///     black interpolates by its raw alpha lane, lin(0.5) x 0.25 = 0.0535 (a decoded alpha would give 0.0109), and
    ///     a three-lane tint with scale 2 reads its unselected alpha lane as one, unscaled, giving 2 lin(0.5) = 0.4281
    ///     (the delegate's 0.25 there would give 0.1070, a scaled one 0.8562).
    /// </summary>
    [Fact]
    public void TintsMultiplyOrInterpolateAndKeepAlpha()
    {
        // <summary>Evaluates the supplied tint over a uniform base color with alpha 0.5 and a fixed vertex sample whose alpha is 0.25.</summary>
        // <param name="tint">The constant or vertex tint declaration.</param>
        // <param name="baseValue">The common base RGB component.</param>
        // <returns>The resulting base-color vector, including retained base alpha.</returns>
        Vector4 Tinted(SceneMaterialLayerTint tint, float baseValue)
        {
            var layer = new SceneMaterialLayer(
                [Input(SceneMaterialLayerInputRole.BaseColor, Linear(baseValue, baseValue, baseValue, 0.5f))], tint);
            return SceneMaterialLayerStackEvaluator.Evaluate(Stack([layer]), NoTexture,
                _ => new Vector4(0.5f, 0.5f, 0.5f, 0.25f)).BaseColor;
        }

        var decoded = new SceneMaterialLayerTint(Vector4.One, SceneMaterialLayerTintOperation.Multiply,
            new SceneVertexAttributeSelection(ColorStream, 0, 4) { DecodeSrgb = true });
        var linear = (float)Math.Pow((0.5 + 0.055) / 1.055, 2.4);
        Assert.Equal(new Vector4(linear, linear, linear, 0.5f), Tinted(decoded, 1));
        var raw = new SceneMaterialLayerTint(Vector4.One, SceneMaterialLayerTintOperation.Multiply,
            new SceneVertexAttributeSelection(ColorStream, 0, 4));
        Assert.Equal(new Vector4(0.5f, 0.5f, 0.5f, 0.5f), Tinted(raw, 1));
        var lerp = new SceneMaterialLayerTint(new Vector4(1, 0.5f, 0.25f, 0.5f), SceneMaterialLayerTintOperation.Lerp);
        Assert.Equal(new Vector4(0.5f, 0.25f, 0.125f, 0.5f), Tinted(lerp, 0));
        var byVertex = new SceneMaterialLayerTint(Vector4.One, SceneMaterialLayerTintOperation.Lerp,
            new SceneVertexAttributeSelection(ColorStream, 0, 4) { DecodeSrgb = true });
        var weighted = (float)(Math.Pow((0.5 + 0.055) / 1.055, 2.4) * 0.25);
        Assert.Equal(new Vector4(weighted, weighted, weighted, 0.5f), Tinted(byVertex, 0));
        var threeLanes = new SceneMaterialLayerTint(Vector4.One, SceneMaterialLayerTintOperation.Lerp,
            new SceneVertexAttributeSelection(ColorStream, 0, 3, 2) { DecodeSrgb = true });
        var doubled = (float)(2 * Math.Pow((0.5 + 0.055) / 1.055, 2.4));
        Assert.Equal(new Vector4(doubled, doubled, doubled, 0.5f), Tinted(threeLanes, 0));
    }

    /// <summary>
    ///     Coverage is the source layer's opacity times the vertex term (0.5 x 0.5), not the accumulated channel, and is
    ///     always clamped (0.5 x 0.5 x 8 = 2 gives 1); the shifted coverage form reads t = 1 without a vertex term, as
    ///     Starfield's alpha path does (t = 0.5 would give 0 here).
    /// </summary>
    [Fact]
    public void CoverageComesFromTheSourceLayer()
    {
        var layers = new[] { ColorLayer(1, 1, 1), Layer(Input(SceneMaterialLayerInputRole.Opacity, Linear(0.5f))) };

        // <summary>Builds a stack whose coverage comes from source layer one multiplied by a selected vertex alpha lane.</summary>
        // <param name="scale">The multiplier applied to that vertex selection.</param>
        // <returns>The stack declaration, leaving actual evaluation to the caller.</returns>
        SceneMaterialLayerStack Covered(float scale)
        {
            return new SceneMaterialLayerStack(layers, [], Rule(), new SceneMaterialLayerOpacity(1, Rule())
            {
                Vertex = new SceneVertexAttributeSelection(ColorStream, 3, 1, scale)
            });
        }

        Assert.Equal(0.25f, SceneMaterialLayerStackEvaluator.Evaluate(Covered(1), NoTexture,
            _ => new Vector4(0.5f, 0, 0, 0)).Opacity);
        Assert.Equal(1f, SceneMaterialLayerStackEvaluator.Evaluate(Covered(8), NoTexture,
            _ => new Vector4(0.5f, 0, 0, 0)).Opacity);
        var shifted = new SceneMaterialLayerStack(layers, [], Rule(), new SceneMaterialLayerOpacity(1, Rule())
        {
            VertexShift = new SceneMaterialLayerMaskRemap(0.25f, 0.5f),
            Remap = new SceneMaterialLayerMaskRemap(0.5f, 0.5f)
        });
        Assert.Equal(1f, SceneMaterialLayerStackEvaluator.Evaluate(shifted, NoTexture, NoVertex).Opacity);
        Assert.Equal(1f, SceneMaterialLayerStackEvaluator.Evaluate(Stack(layers), NoTexture, NoVertex).Opacity);
    }

    /// <summary>
    ///     A constant in an unknown space has no value and is refused where it is used; an sRGB constant is linearized;
    ///     an unused layer is never evaluated, so neither its unknown constant nor its texture is touched.
    /// </summary>
    [Fact]
    public void ConstantsConvertAndUnusedLayersAreNotEvaluated()
    {
        var unknown = Layer(Input(SceneMaterialLayerInputRole.BaseColor,
            SceneMaterialLayerSample.Constant(new Vector4(0.5f), SceneColorSpace.Unknown)));
        Assert.Throws<InvalidDataException>(() =>
            SceneMaterialLayerStackEvaluator.Evaluate(Stack([unknown]), NoTexture, NoVertex));
        var srgb = Layer(Input(SceneMaterialLayerInputRole.BaseColor,
            SceneMaterialLayerSample.Constant(new Vector4(0.5f), SceneColorSpace.Srgb)));
        var linear = (float)Math.Pow((0.5 + 0.055) / 1.055, 2.4);
        Assert.Equal(new Vector4(linear, linear, linear, 0.5f),
            SceneMaterialLayerStackEvaluator.Evaluate(Stack([srgb]), NoTexture, NoVertex).BaseColor);
        var sampled = Layer(Input(SceneMaterialLayerInputRole.BaseColor, Texture(1)));
        var surface = SceneMaterialLayerStackEvaluator.Evaluate(Stack([ColorLayer(1, 1, 1), unknown, sampled]),
            NoTexture, NoVertex);
        Assert.Equal(Vector4.One, surface.BaseColor);
    }

    /// <summary>
    ///     RE-SF1's PositionContrast windows in float32 with the shader's constants: the vertex window (lo, r) and the
    ///     contrast window (lo2, r2), as a reader declares them.
    /// </summary>
    /// <param name="position">p.</param>
    /// <param name="contrast">c.</param>
    /// <returns>lo, r, lo2 and r2.</returns>
    private static (float Low, float Range, float Low2, float Range2) PositionContrastWindows(float position,
        float contrast)
    {
        var high = MathF.Min(2 * position, 1);
        var low = MathF.Min(MathF.Max(2 * position - 1, 0), 0.999f);
        var range = MathF.Max(high - low, 0.001f);
        var center = low + range / 2;
        var half = contrast * range / 2;
        var high2 = MathF.Min(MathF.Max(center + half, 0.001f), 1);
        var low2 = MathF.Min(MathF.Max(center - half, 0), 0.999f);
        return (low, range, low2, MathF.Max(high2 - low2, 0.001f));
    }

    /// <summary>RE-SF1's PositionContrast weight in float32, transcribed from the verified report (section 3, G3).</summary>
    /// <param name="mask">m.</param>
    /// <param name="vertex">t.</param>
    /// <param name="position">p.</param>
    /// <param name="contrast">c.</param>
    /// <returns>W.</returns>
    private static float PositionContrast(float mask, float vertex, float position, float contrast)
    {
        var (low, range, low2, range2) = PositionContrastWindows(position, contrast);
        var a = MathF.Min(MathF.Max(vertex - low, 0), range) / range;
        var x = Math.Clamp(mask - 1 + 2 * a, 0f, 1f);
        return MathF.Min(MathF.Max(x - low2, 0), range2) / range2;
    }

    /// <summary>
    ///     Evaluates a black-to-white PositionContrast blend declared as a reader would, so the base color's red is the
    ///     weight.
    /// </summary>
    /// <param name="position">p.</param>
    /// <param name="contrast">c.</param>
    /// <param name="vertex">The raw vertex channel V.</param>
    /// <param name="mask">The mask texel m.</param>
    /// <param name="shifted">
    ///     Whether the vertex term shifts the mask; false multiplies it into the mask and applies the contrast window
    ///     unshifted (the verifier's plain-window near miss).
    /// </param>
    /// <param name="intensity">The blender intensity, which multiplies the mask texel.</param>
    /// <param name="detail">The detail texel D, which multiplies the vertex term, or null for no detail term.</param>
    /// <returns>The evaluated weight.</returns>
    private static float PositionContrastWeight(float position, float contrast, float vertex, float mask,
        bool shifted, float intensity = 1, float? detail = null)
    {
        var (low, range, low2, range2) = PositionContrastWindows(position, contrast);
        var declared = new SceneMaterialLayerMask(intensity, new SceneMaterialLayerMaskRemap(low2, range2))
        {
            Texture = Texture(1, Select(SceneTextureChannel.Red)),
            Vertex = new SceneVertexAttributeSelection(ColorStream, 0, 1),
            Detail = detail is null ? null : Texture(2, Select(SceneTextureChannel.Red)),
            VertexShift = shifted ? new SceneMaterialLayerMaskRemap(low, range) : null,
            Saturate = true
        };
        return SceneMaterialLayerStackEvaluator.Evaluate(Stack([ColorLayer(0, 0, 0), ColorLayer(1, 1, 1)],
                Blend(1, declared, Channel(SceneMaterialLayerChannel.BaseColor))),
            Texels((1, new Vector4(mask, 0, 0, 1)), (2, new Vector4(detail ?? 0, 0, 0, 1))),
            _ => new Vector4(vertex, 0, 0, 0)).BaseColor.X;
    }

    /// <summary>RE-SF1's overlay, transcribed: sat(2 b (0.5 + w (l - 0.5))).</summary>
    /// <param name="accumulated">b.</param>
    /// <param name="layer">l.</param>
    /// <param name="weight">w.</param>
    /// <returns>The overlay.</returns>
    private static float Overlay(double accumulated, double layer, double weight)
    {
        return (float)Math.Clamp(2 * accumulated * (0.5 + weight * (layer - 0.5)), 0, 1);
    }

    /// <summary>Mixes a roughness constant onto another by one scalar operator and a maskless weight.</summary>
    /// <param name="accumulated">The lower roughness.</param>
    /// <param name="layer">The upper roughness.</param>
    /// <param name="weight">The weight.</param>
    /// <param name="operation">The operator.</param>
    /// <param name="scale">The Multiply scale.</param>
    /// <param name="clamp">Whether the result is clamped.</param>
    /// <returns>The evaluated roughness.</returns>
    private static float Mix(float accumulated, float layer, float weight, SceneMaterialLayerBlendOperation operation,
        float scale = 1, bool clamp = false)
    {
        var stack = Stack([
                Layer(Input(SceneMaterialLayerInputRole.Roughness, Linear(accumulated))),
                Layer(Input(SceneMaterialLayerInputRole.Roughness, Linear(layer)))
            ],
            Blend(1, Maskless(weight), Channel(SceneMaterialLayerChannel.Roughness, operation, scale, clamp)));
        return SceneMaterialLayerStackEvaluator.Evaluate(stack, NoTexture, NoVertex).Roughness;
    }

    /// <summary>A sample delegate returning fixed texels by image index.</summary>
    /// <param name="texels">The image indices and their texels.</param>
    /// <returns>The delegate.</returns>
    private static Func<SceneMaterialLayerSample, Vector4> Texels(params (int Image, Vector4 Texel)[] texels)
    {
        var map = texels.ToDictionary(texel => texel.Image, texel => texel.Texel);
        return sample => map[sample.Binding!.Value.ImageIndex];
    }

    /// <summary>Compares a normal within single-precision input rounding.</summary>
    /// <param name="expected">The hand-computed normal.</param>
    /// <param name="actual">The evaluated normal.</param>
    private static void Near(Vector3 expected, Vector3 actual)
    {
        Assert.Equal(expected.X, actual.X, 1e-6);
        Assert.Equal(expected.Y, actual.Y, 1e-6);
        Assert.Equal(expected.Z, actual.Z, 1e-6);
    }

    /// <summary>The raw bits of a vector's components.</summary>
    /// <param name="value">The vector.</param>
    /// <returns>Four raw Float32 bit patterns.</returns>
    private static int[] Bits(Vector4 value)
    {
        return
        [
            BitConverter.SingleToInt32Bits(value.X), BitConverter.SingleToInt32Bits(value.Y),
            BitConverter.SingleToInt32Bits(value.Z), BitConverter.SingleToInt32Bits(value.W)
        ];
    }
}
