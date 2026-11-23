// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Recognizes exact independent sampled-channel factors without duplicating source layer equations.</summary>
/// <remarks>
///     Consumed channels use identity swizzles and replacement or modulation without active clamps.
///     The proof applies to arbitrary source factors; the static material summary separately admits clamps
///     known to be inactive at its fixed rest factor. Pixel conversion and complete material admission remain separate.
/// </remarks>
public readonly struct SceneTextureLayerProjection
{
    private readonly SceneTextureLayerComponentProjection _red;
    private readonly SceneTextureLayerComponentProjection _green;
    private readonly SceneTextureLayerComponentProjection _blue;
    private readonly SceneTextureLayerComponentProjection _alpha;

    /// <summary>Retains four constant-size scalar proofs and their exact consumed-channel domain.</summary>
    /// <param name="channels">The proved RGBA bit mask.</param>
    /// <param name="red">The red coefficient, used only when selected.</param>
    /// <param name="green">The green coefficient, used only when selected.</param>
    /// <param name="blue">The blue coefficient, used only when selected.</param>
    /// <param name="alpha">The alpha coefficient, used only when selected.</param>
    private SceneTextureLayerProjection(int channels, SceneTextureLayerComponentProjection red,
        SceneTextureLayerComponentProjection green, SceneTextureLayerComponentProjection blue,
        SceneTextureLayerComponentProjection alpha)
    {
        ConsumedChannels = channels;
        _red = red;
        _green = green;
        _blue = blue;
        _alpha = alpha;
    }

    /// <summary>The RGBA bit mask identifying the channels whose algebra was proved.</summary>
    public int ConsumedChannels { get; }

    /// <summary>Returns one proved factor without inventing coefficients for unconsumed channels.</summary>
    /// <param name="channel">Zero-based RGBA channel, from zero through three.</param>
    /// <returns>The exact source participation and scalar layer coefficient.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The channel is outside the proved domain.</exception>
    public SceneTextureLayerComponentProjection GetComponent(int channel)
    {
        if ((uint)channel >= 4 || (ConsumedChannels & (1 << channel)) == 0)
        {
            throw new ArgumentOutOfRangeException(nameof(channel));
        }

        return channel switch { 0 => _red, 1 => _green, 2 => _blue, _ => _alpha };
    }

    /// <summary>Supplies the identity scalar projection for factors with no source texture layer.</summary>
    /// <param name="consumedChannels">Nonempty RGBA bit mask, from one through fifteen.</param>
    /// <returns>Every consumed channel retains its source factor with coefficient one.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The mask is empty or contains unsupported bits.</exception>
    public static SceneTextureLayerProjection Identity(int consumedChannels)
    {
        ValidateMask(consumedChannels);
        var identity = new SceneTextureLayerComponentProjection(true, 1);
        return new SceneTextureLayerProjection(consumedChannels, identity, identity, identity, identity);
    }

    /// <summary>Proves a single layer's affine scalar factors independently of any material's current values.</summary>
    /// <param name="layer">The immutable original texture occurrence and equations.</param>
    /// <param name="consumedChannels">Nonempty RGBA channel mask; unconsumed equations and selectors do not affect the result.</param>
    /// <param name="projection">The proved coefficients on success, otherwise an empty value.</param>
    /// <returns>False for consumed clamps, nonidentity selectors or unrecognized equations.</returns>
    /// <exception cref="ArgumentNullException">The layer is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The mask is empty or contains unsupported bits.</exception>
    /// <remarks>
    ///     Multiplying two finite Float32 coefficients is exact in binary64, including signed and subnormal products.
    ///     Applying the result to an animated value still requires independent rounding and range certification.
    /// </remarks>
    public static bool TryCreate(SceneTextureLayer layer, int consumedChannels,
        out SceneTextureLayerProjection projection)
    {
        ArgumentNullException.ThrowIfNull(layer);
        ValidateMask(consumedChannels);
        projection = default;
        if (layer.ClampResult)
        {
            return false;
        }

        Span<SceneTextureLayerComponentProjection> components = stackalloc SceneTextureLayerComponentProjection[4];
        components.Clear();
        for (var channel = 0; channel < 4; channel++)
        {
            if ((consumedChannels & (1 << channel)) == 0)
            {
                continue;
            }

            var equation = channel == 3 ? layer.AlphaOp : layer.ColorOp;
            if (equation.Clamp || !IsIdentitySwizzle(layer.Swizzle, channel) ||
                !TrySourceParticipation(equation, channel, out var usesSource))
            {
                return false;
            }

            var multiplier = Component(layer.Constant, channel) * Component(layer.ResultScale, channel);
            components[channel] = new SceneTextureLayerComponentProjection(usesSource, multiplier);
        }

        projection = new SceneTextureLayerProjection(consumedChannels, components[0], components[1], components[2],
            components[3]);
        return true;
    }

    /// <summary>Shares replacement/modulation recognition with static summaries that separately prove their clamps inactive.</summary>
    /// <param name="equation">The source equation for one consumed channel.</param>
    /// <param name="channel">The already bounded RGBA index.</param>
    /// <param name="usesSource">True for modulation and false for replacement when recognition succeeds.</param>
    /// <returns>Whether the equation is an independent sampled-channel multiplication.</returns>
    internal static bool TrySourceParticipation(SceneBlendEquation equation, int channel, out bool usesSource)
    {
        usesSource = true;
        if (equation.Operation != SceneBlendOperation.Add)
        {
            return false;
        }

        if (IsFactor(equation.SourceFactor, channel, 1, 0, SceneBlendInput.Zero) &&
            IsFactor(equation.DestinationFactor, channel, 0, 0, SceneBlendInput.Zero))
        {
            usesSource = false;
            return true;
        }

        return (IsFactor(equation.SourceFactor, channel, 0, 1, SceneBlendInput.DestinationColor) &&
                IsFactor(equation.DestinationFactor, channel, 0, 0, SceneBlendInput.Zero)) ||
               (IsFactor(equation.SourceFactor, channel, 0, 0, SceneBlendInput.Zero) &&
                IsFactor(equation.DestinationFactor, channel, 0, 1, SceneBlendInput.SourceColor));
    }

    /// <summary>Recognizes identity only for the consumed channel without inspecting irrelevant selectors.</summary>
    /// <param name="swizzle">The retained RGBA source selectors.</param>
    /// <param name="channel">The already bounded consumed RGBA index.</param>
    /// <returns>Whether the selected texture component is unchanged.</returns>
    internal static bool IsIdentitySwizzle(SceneTextureSwizzle swizzle, int channel)
    {
        return channel switch
        {
            0 => swizzle.Red == SceneTextureChannel.Red,
            1 => swizzle.Green == SceneTextureChannel.Green,
            2 => swizzle.Blue == SceneTextureChannel.Blue,
            _ => swizzle.Alpha == SceneTextureChannel.Alpha
        };
    }

    /// <summary>Matches one exact coefficient and selector, including alpha's equivalent color-component spelling.</summary>
    /// <param name="term">The retained affine blend term.</param>
    /// <param name="channel">The bounded RGBA component.</param>
    /// <param name="constant">The required additive coefficient.</param>
    /// <param name="scale">The required input multiplier.</param>
    /// <param name="input">The required selector when its multiplier is nonzero.</param>
    /// <returns>Whether all consumed coefficients and the active selector match.</returns>
    private static bool IsFactor(SceneBlendTerm term, int channel, double constant, double scale, SceneBlendInput input)
    {
        return Component(term.Constant, channel) == constant && Component(term.Scale, channel) == scale &&
               (scale == 0 || term.Input == input || (channel == 3 &&
                                                      ((input == SceneBlendInput.SourceColor &&
                                                        term.Input == SceneBlendInput.SourceAlpha) ||
                                                       (input == SceneBlendInput.DestinationColor &&
                                                        term.Input == SceneBlendInput.DestinationAlpha))));
    }

    /// <summary>Reads a retained Float32 coefficient exactly into the binary64 multiplication domain.</summary>
    /// <param name="value">The original RGBA coefficients.</param>
    /// <param name="channel">The bounded RGBA index.</param>
    /// <returns>The selected coefficient without rounding.</returns>
    private static double Component(Vector4 value, int channel)
    {
        return SceneBlendTerm.GetComponent(value, channel);
    }

    /// <summary>Rejects empty or out-of-domain channel masks before inspecting source equations.</summary>
    /// <param name="mask">The requested RGBA bit mask.</param>
    /// <exception cref="ArgumentOutOfRangeException">The mask does not select one or more RGBA components.</exception>
    private static void ValidateMask(int mask)
    {
        if (mask is < 1 or > 15)
        {
            throw new ArgumentOutOfRangeException(nameof(mask));
        }
    }
}
