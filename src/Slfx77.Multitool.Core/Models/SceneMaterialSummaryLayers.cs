using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Recognizes single texture programs expressible by existing scalar-times-map material fields.</summary>
/// <remarks>This is algebra over normalized sampled channels. Image range, transfer functions, and actual
/// renderer admission remain separate; this helper does not bake images or read format-specific metadata.</remarks>
internal static class SceneMaterialSummaryLayers
{
    /// <summary>Projects a unique role's independent channel modulation while retaining every unsupported layer in source state.</summary>
    /// <param name="source">The immutable source layer program.</param>
    /// <param name="role">The role represented by one portable texture binding.</param>
    /// <param name="factor">The source channel accumulator before sampling.</param>
    /// <param name="channels">RGBA channel mask; unconsumed channels do not affect admission.</param>
    /// <param name="allowTint">Whether scalar factors can express the layer's color multiplication.</param>
    /// <param name="issues">The current material's collected projection limitations.</param>
    /// <returns>A binding and derived factor, or the unchanged factor and no binding when a program needs lowering.</returns>
    internal static (SceneTextureBinding? Binding, Vector4 Factor) Project(SceneMaterialSource source,
        SceneTextureLayerRole role, Vector4 factor, int channels, bool allowTint,
        List<SceneMaterialSummaryIssue> issues)
    {
        SceneTextureLayer? selected = null;
        var selectedIndex = -1;
        for (var index = 0; index < source.Layers.Count; index++)
        {
            var layer = source.Layers[index];
            if (layer.Role != role) continue;
            if (selected is not null)
            {
                issues.Add(new($"layers/{index}", "Multiple layers for this role require an ordered layer program or image baking."));
                return (null, factor);
            }
            selected = layer;
            selectedIndex = index;
        }
        if (selected is null) return (null, factor);
        var projected = factor;
        for (var channel = 0; channel < 4; channel++)
        {
            if ((channels & (1 << channel)) == 0) continue;
            if (SelectedChannel(selected.Swizzle, channel) != SelectedChannel(SceneTextureSwizzle.Identity, channel))
                return Unavailable(selectedIndex, factor, issues, "Channel selection requires an explicitly derived texture or a richer material binding.");
            var equation = channel == 3 ? selected.AlphaOp : selected.ColorOp;
            if (!TryAccumulator(equation, channel, Component(factor, channel), out var accumulator))
                return Unavailable(selectedIndex, factor, issues, "This layer equation is not a single sampled-channel multiplication.");
            var beforeScale = accumulator * Component(selected.Constant, channel);
            if (equation.Clamp && (beforeScale < 0 || beforeScale > 1))
                return Unavailable(selectedIndex, factor, issues, "Intermediate clamping changes the sampled-channel response and requires layer lowering.");
            var value = beforeScale * Component(selected.ResultScale, channel);
            if (selected.ClampResult && (value < 0 || value > 1))
                return Unavailable(selectedIndex, factor, issues, "Final clamping changes the sampled-channel response and requires layer lowering.");
            var rounded = (float)value;
            if (!double.IsFinite(value) || !float.IsFinite(rounded))
                return Unavailable(selectedIndex, factor, issues, "The layer multiplier exceeds the finite portable scalar domain.");
            if (!allowTint && rounded != 1)
                return Unavailable(selectedIndex, factor, issues, "This data-map role cannot fold encoded-channel tint into its existing material control.");
            projected = SetComponent(projected, channel, rounded);
        }
        return (selected.Binding, projected);
    }

    /// <summary>Identifies replacement or modulation without treating arbitrary blend functions as ordinary map sampling.</summary>
    /// <param name="equation">The source equation for the relevant channel.</param>
    /// <param name="channel">The output component.</param>
    /// <param name="prior">Its initial source accumulator.</param>
    /// <param name="factor">One for replacement, or the unchanged prior accumulator for modulation.</param>
    /// <returns>Whether the exact algebra is recognized.</returns>
    private static bool TryAccumulator(SceneBlendEquation equation, int channel, double prior, out double factor)
    {
        factor = prior;
        if (equation.Operation != SceneBlendOperation.Add) return false;
        if (IsFactor(equation.SourceFactor, channel, 1, 0, SceneBlendInput.Zero) &&
            IsFactor(equation.DestinationFactor, channel, 0, 0, SceneBlendInput.Zero))
        {
            factor = 1;
            return true;
        }
        return IsFactor(equation.SourceFactor, channel, 0, 1, SceneBlendInput.DestinationColor) &&
                   IsFactor(equation.DestinationFactor, channel, 0, 0, SceneBlendInput.Zero) ||
               IsFactor(equation.SourceFactor, channel, 0, 0, SceneBlendInput.Zero) &&
                   IsFactor(equation.DestinationFactor, channel, 0, 1, SceneBlendInput.SourceColor);
    }

    /// <summary>Matches only the consumed coefficient and input, including alpha's equivalent color-component spelling.</summary>
    private static bool IsFactor(SceneBlendTerm term, int channel, double constant, double scale, SceneBlendInput input) =>
        Component(term.Constant, channel) == constant && Component(term.Scale, channel) == scale &&
        (scale == 0 || term.Input == input || channel == 3 &&
            (input == SceneBlendInput.SourceColor && term.Input == SceneBlendInput.SourceAlpha ||
             input == SceneBlendInput.DestinationColor && term.Input == SceneBlendInput.DestinationAlpha));

    /// <summary>Records one concrete limitation and retains the original accumulator without inventing a binding.</summary>
    private static (SceneTextureBinding? Binding, Vector4 Factor) Unavailable(int index, Vector4 factor,
        List<SceneMaterialSummaryIssue> issues, string reason)
    {
        issues.Add(new($"layers/{index}", reason));
        return (null, factor);
    }

    /// <summary>Returns one explicitly selected source texture channel.</summary>
    private static SceneTextureChannel SelectedChannel(SceneTextureSwizzle swizzle, int channel) => channel switch
    {
        0 => swizzle.Red,
        1 => swizzle.Green,
        2 => swizzle.Blue,
        _ => swizzle.Alpha
    };

    /// <summary>Reads a component as a double without modifying the owned source vector.</summary>
    private static double Component(Vector4 value, int channel) => SceneBlendTerm.GetComponent(value, channel);

    /// <summary>Replaces one output component while preserving unconsumed channels.</summary>
    private static Vector4 SetComponent(Vector4 value, int channel, float component) => channel switch
    {
        0 => value with { X = component },
        1 => value with { Y = component },
        2 => value with { Z = component },
        _ => value with { W = component }
    };
}
