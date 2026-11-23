using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Recognizes single texture programs expressible by existing scalar-times-map material fields.</summary>
/// <remarks>
///     This is algebra over normalized sampled channels. Image range, transfer functions, and actual
///     renderer admission remain separate; this helper does not bake images or read format-specific metadata.
/// </remarks>
internal static class SceneMaterialSummaryLayers
{
    /// <summary>
    ///     Projects a unique role's independent channel modulation while retaining every unsupported layer in source
    ///     state.
    /// </summary>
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
            if (layer.Role != role)
            {
                continue;
            }

            if (selected is not null)
            {
                issues.Add(new SceneMaterialSummaryIssue($"layers/{index}",
                    "Multiple layers for this role require an ordered layer program or image baking."));
                return (null, factor);
            }

            selected = layer;
            selectedIndex = index;
        }

        if (selected is null)
        {
            return (null, factor);
        }

        // The summary's layer loop reports these layers; no ordinary binding reproduces a generator, factor or clamp.
        if (selected.CoordinateGenerator is not null || selected.VertexFactor is not null || selected.ClampSample)
        {
            return (null, factor);
        }

        var projected = factor;
        for (var channel = 0; channel < 4; channel++)
        {
            if ((channels & (1 << channel)) == 0)
            {
                continue;
            }

            if (!SceneTextureLayerProjection.IsIdentitySwizzle(selected.Swizzle, channel))
            {
                return Unavailable(selectedIndex, factor, issues,
                    "Channel selection requires an explicitly derived texture or a richer material binding.");
            }

            var equation = channel == 3 ? selected.AlphaOp : selected.ColorOp;
            if (!SceneTextureLayerProjection.TrySourceParticipation(equation, channel, out var usesSource))
            {
                return Unavailable(selectedIndex, factor, issues,
                    "This layer equation is not a single sampled-channel multiplication.");
            }

            var accumulator = usesSource ? Component(factor, channel) : 1;
            var beforeScale = accumulator * Component(selected.Constant, channel);
            if (equation.Clamp && (beforeScale < 0 || beforeScale > 1))
            {
                return Unavailable(selectedIndex, factor, issues,
                    "Intermediate clamping changes the sampled-channel response and requires layer lowering.");
            }

            var value = beforeScale * Component(selected.ResultScale, channel);
            if (selected.ClampResult && (value < 0 || value > 1))
            {
                return Unavailable(selectedIndex, factor, issues,
                    "Final clamping changes the sampled-channel response and requires layer lowering.");
            }

            var rounded = (float)value;
            if (!double.IsFinite(value) || !float.IsFinite(rounded))
            {
                return Unavailable(selectedIndex, factor, issues,
                    "The layer multiplier exceeds the finite portable scalar domain.");
            }

            if (!allowTint && rounded != 1)
            {
                return Unavailable(selectedIndex, factor, issues,
                    "This data-map role cannot fold encoded-channel tint into its existing material control.");
            }

            projected = SetComponent(projected, channel, rounded);
        }

        return (selected.Binding, projected);
    }

    /// <summary>Records one concrete limitation and retains the original accumulator without inventing a binding.</summary>
    private static (SceneTextureBinding? Binding, Vector4 Factor) Unavailable(int index, Vector4 factor,
        List<SceneMaterialSummaryIssue> issues, string reason)
    {
        issues.Add(new SceneMaterialSummaryIssue($"layers/{index}", reason));
        return (null, factor);
    }

    /// <summary>Reads a component as a double without modifying the owned source vector.</summary>
    private static double Component(Vector4 value, int channel)
    {
        return SceneBlendTerm.GetComponent(value, channel);
    }

    /// <summary>Replaces one output component while preserving unconsumed channels.</summary>
    private static Vector4 SetComponent(Vector4 value, int channel, float component)
    {
        return channel switch
        {
            0 => value with { X = component },
            1 => value with { Y = component },
            2 => value with { Z = component },
            _ => value with { W = component }
        };
    }
}
