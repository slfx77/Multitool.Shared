namespace Slfx77.Multitool.Core.Models;

/// <summary>Describes how declared blend and alpha-test state fit the portable alpha modes.</summary>
/// <remarks>
///     Exactness applies only to alpha-summary algebra with source and destination components in [0,1].
///     It does not admit signed/HDR inputs, GPU rounding, color-space conversion, depth, ordering or a complete
///     material. Opaque and Mask summarize visibility, not the alpha stored in a render target. Blend, Additive and
///     Subtractive additionally require the portable profile's separate alpha equation. Source state is never changed.
/// </remarks>
public sealed class SceneMaterialAlphaSummary
{
    /// <summary>Creates a derivation result without exposing an alternative mutable source-state representation.</summary>
    /// <param name="mode">The recognized portable candidate, or null when none is available.</param>
    /// <param name="cutoff">A usable mask threshold, or null when not applicable or unavailable.</param>
    /// <param name="isExact">Whether complete declarations match the portable summary in its stated domain.</param>
    /// <param name="requiresConversion">Whether using the candidate requires an explicit conversion or lowering.</param>
    /// <param name="reason">The mapping result and any limitation preventing direct use.</param>
    private SceneMaterialAlphaSummary(SceneAlphaMode? mode, float? cutoff, bool isExact,
        bool requiresConversion, string reason)
    {
        Mode = mode;
        Cutoff = cutoff;
        IsExact = isExact;
        RequiresConversion = requiresConversion;
        Reason = reason;
    }

    /// <summary>The recognized portable candidate; null means no available mode, not an opaque fallback.</summary>
    public SceneAlphaMode? Mode { get; }

    /// <summary>The mask threshold when representable; other modes and unavailable mappings have no cutoff.</summary>
    public float? Cutoff { get; }

    /// <summary>Whether complete blend/test declarations match this alpha summary over normalized components.</summary>
    public bool IsExact { get; }

    /// <summary>Whether using the candidate requires explicit conversion; this does not promise a converter exists.</summary>
    public bool RequiresConversion { get; }

    /// <summary>The mapping explanation, including undeclared state, conversion requirements and unavailable behavior.</summary>
    public string Reason { get; }

    /// <summary>Derives a bounded alpha-only summary without guessing absent engine state or inspecting source formats.</summary>
    /// <param name="state">The immutable source render state, or null when no state is declared.</param>
    /// <returns>A constant-time, constant-space result; incomplete declarations never produce an exact result.</returns>
    public static SceneMaterialAlphaSummary Derive(SceneRenderState? state)
    {
        SceneMaterialAlphaSummary result;
        if (state?.Blend is { Enabled: true } && state.AlphaTest is { Enabled: true })
        {
            result = new SceneMaterialAlphaSummary(null, null, false, false,
                "Blending and alpha testing are both enabled; no single portable alpha mode expresses their combined behavior.");
        }
        else if (state?.AlphaTest is { Enabled: true } alphaTest)
        {
            result = DeriveAlphaTest(alphaTest);
        }
        else
        {
            result = DeriveBlend(state?.Blend);
        }

        if (state?.Blend is not null && state.AlphaTest is not null)
        {
            return result;
        }

        var missing = state?.Blend is null
            ? state?.AlphaTest is null ? "Blend and alpha-test state are undeclared." : "Blend state is undeclared."
            : "Alpha-test state is undeclared.";
        return new SceneMaterialAlphaSummary(result.Mode, result.Cutoff, false, result.RequiresConversion,
            $"{result.Reason} {missing} The candidate does not establish an engine default.");
    }

    /// <summary>Maps an enabled comparison to the portable greater-than-or-equal mask when a cutoff is available.</summary>
    /// <param name="test">The retained enabled alpha comparison in its declared numeric domain.</param>
    /// <returns>An exact mask, an explicitly converted threshold, or an unavailable mapping.</returns>
    private static SceneMaterialAlphaSummary DeriveAlphaTest(SceneAlphaTest test)
    {
        if (test.Reference is < 0 or > 1)
        {
            return new SceneMaterialAlphaSummary(null, null, false, false,
                "The alpha-test reference is outside [0,1]; no normalized mask cutoff is available.");
        }

        if (test.Compare is not (SceneCompareFunction.GreaterEqual or SceneCompareFunction.Greater))
        {
            return new SceneMaterialAlphaSummary(null, null, false, false,
                "The alpha comparison is not expressible by the portable greater-than-or-equal mask.");
        }

        var cutoff = (float)test.Reference;
        if (test.Compare == SceneCompareFunction.GreaterEqual && cutoff == test.Reference)
        {
            return new SceneMaterialAlphaSummary(SceneAlphaMode.Mask, cutoff, true, false,
                "The enabled greater-than-or-equal test has an exactly representable normalized cutoff.");
        }

        // Choose the first single at or above the reference (strictly above for Greater), without epsilon guesses.
        if (cutoff < test.Reference ||
            (test.Compare == SceneCompareFunction.Greater && cutoff == test.Reference))
        {
            cutoff = float.BitIncrement(cutoff);
        }

        if (cutoff > 1)
        {
            return new SceneMaterialAlphaSummary(null, null, false, false,
                "The strict alpha comparison has no portable normalized cutoff above its reference.");
        }

        return new SceneMaterialAlphaSummary(SceneAlphaMode.Mask, cutoff, false, true,
            "Converted: the cutoff is the first representable single satisfying the source comparison. " +
            "This preserves comparison on single-precision alpha inputs, not equality over every real-valued alpha or GPU quantization.");
    }

    /// <summary>Recognizes portable RGB factors and independently checks their alpha equation and clamping.</summary>
    /// <param name="blend">The source blend declaration, including disabled or undeclared state.</param>
    /// <returns>A recognized candidate with explicit limits, or no candidate for unsupported algebra.</returns>
    private static SceneMaterialAlphaSummary DeriveBlend(SceneBlendState? blend)
    {
        if (blend is null || !blend.Enabled)
        {
            return new SceneMaterialAlphaSummary(SceneAlphaMode.Opaque, null, true, false,
                "No enabled blend or alpha test contributes to the declared alpha behavior.");
        }

        SceneAlphaMode mode;
        bool expectedAlpha;
        var ignoresSourceAlpha = false;
        if (MatchesEquation(blend.ColorEquation, 0, 3, 1, 0, 0, 0, SceneBlendOperation.Add))
        {
            mode = SceneAlphaMode.Opaque;
            expectedAlpha = MatchesEquation(blend.AlphaEquation, 3, 1, 1, 0, 0, 0, SceneBlendOperation.Add);
        }
        else if (MatchesEquation(blend.ColorEquation, 0, 3, 0, 1, 1, -1, SceneBlendOperation.Add))
        {
            mode = SceneAlphaMode.Blend;
            expectedAlpha = MatchesEquation(blend.AlphaEquation, 3, 1, 1, 0, 1, -1, SceneBlendOperation.Add);
        }
        else if (MatchesEquation(blend.ColorEquation, 0, 3, 0, 1, 1, 0, SceneBlendOperation.Add))
        {
            mode = SceneAlphaMode.Additive;
            expectedAlpha = MatchesEquation(blend.AlphaEquation, 3, 1, 1, 0, 1, 0, SceneBlendOperation.Add);
        }
        else if (MatchesEquation(blend.ColorEquation, 0, 3, 1, 0, 1, 0, SceneBlendOperation.Add))
        {
            mode = SceneAlphaMode.Additive;
            expectedAlpha = MatchesEquation(blend.AlphaEquation, 3, 1, 1, 0, 1, 0, SceneBlendOperation.Add);
            ignoresSourceAlpha = true;
        }
        else if (MatchesEquation(blend.ColorEquation, 0, 3, 0, 1, 1, 0, SceneBlendOperation.ReverseSubtract))
        {
            mode = SceneAlphaMode.Subtractive;
            expectedAlpha = KeepsDestinationAlpha(blend.AlphaEquation);
        }
        else if (MatchesEquation(blend.ColorEquation, 0, 3, 1, 0, 1, 0, SceneBlendOperation.ReverseSubtract))
        {
            mode = SceneAlphaMode.Subtractive;
            expectedAlpha = KeepsDestinationAlpha(blend.AlphaEquation);
            ignoresSourceAlpha = true;
        }
        else
        {
            return new SceneMaterialAlphaSummary(null, null, false, false,
                "The RGB blend equations, including per-channel or destination-dependent factors, have no recognized portable alpha mode.");
        }

        var issues = string.Empty;
        if (!expectedAlpha)
        {
            issues += " The separate alpha equation does not match the candidate's alpha behavior.";
        }

        if (blend.ColorEquation.Clamp != blend.AlphaEquation.Clamp)
        {
            issues +=
                " RGB and alpha declare different final clamping; the portable mode cannot retain that distinction.";
        }

        if (mode is SceneAlphaMode.Additive or SceneAlphaMode.Subtractive &&
            (!blend.ColorEquation.Clamp || !blend.AlphaEquation.Clamp))
        {
            issues += mode == SceneAlphaMode.Additive
                ? " Unclamped additive output can exceed [0,1]; the portable normalized profile cannot retain it."
                : " Unclamped subtractive output can fall below zero; the portable normalized profile cannot retain it.";
        }

        if (ignoresSourceAlpha)
        {
            issues += " ONE/ONE ignores source alpha in RGB. The portable " + mode +
                      " profile multiplies RGB by alpha; " +
                      "premultiplied or alpha-independent input needs explicit lowering, whose availability is not established here.";
        }

        return new SceneMaterialAlphaSummary(mode, null, issues.Length == 0, issues.Length != 0,
            issues.Length == 0
                ? "The declared blend algebra matches the portable alpha profile over normalized source and destination components."
                : $"The recognized RGB candidate is {mode}.{issues}");
    }

    /// <summary>Recognizes the subtractive alpha equation, which keeps destination alpha unchanged.</summary>
    /// <param name="equation">The source alpha equation.</param>
    /// <returns>True for ZERO/ONE with addition or reverse subtraction; both give exactly the destination alpha.</returns>
    private static bool KeepsDestinationAlpha(SceneBlendEquation equation)
    {
        return MatchesEquation(equation, 3, 1, 0, 0, 1, 0, SceneBlendOperation.Add) ||
               MatchesEquation(equation, 3, 1, 0, 0, 1, 0, SceneBlendOperation.ReverseSubtract);
    }

    /// <summary>Matches one equation with the given operation over exactly its used output components.</summary>
    /// <param name="equation">The source equation; unused components remain retained but do not affect this match.</param>
    /// <param name="firstComponent">The first RGB or alpha component to inspect.</param>
    /// <param name="componentCount">Three for RGB or one for alpha.</param>
    /// <param name="sourceConstant">The expected constant source factor.</param>
    /// <param name="sourceAlphaScale">The expected source-factor multiplier of source alpha.</param>
    /// <param name="destinationConstant">The expected constant destination factor.</param>
    /// <param name="destinationAlphaScale">The expected destination-factor multiplier of source alpha.</param>
    /// <param name="operation">The expected operation applied to the two factored terms.</param>
    /// <returns>True when the operation and all used factors equal the declared profile without sampling or tolerances.</returns>
    private static bool MatchesEquation(SceneBlendEquation equation, int firstComponent, int componentCount,
        double sourceConstant, double sourceAlphaScale, double destinationConstant, double destinationAlphaScale,
        SceneBlendOperation operation)
    {
        return equation.Operation == operation &&
               MatchesFactor(equation.SourceFactor, firstComponent, componentCount, sourceConstant, sourceAlphaScale) &&
               MatchesFactor(equation.DestinationFactor, firstComponent, componentCount, destinationConstant,
                   destinationAlphaScale);
    }

    /// <summary>Recognizes constant and source-alpha factors including inactive selectors and alpha-channel aliases.</summary>
    /// <param name="factor">The exact componentwise source factor.</param>
    /// <param name="firstComponent">The first output component in use.</param>
    /// <param name="componentCount">The bounded number of used components.</param>
    /// <param name="expectedConstant">The expected constant coefficient.</param>
    /// <param name="expectedAlphaScale">The expected source-alpha coefficient.</param>
    /// <returns>True when every used component has the expected affine coefficients.</returns>
    private static bool MatchesFactor(SceneBlendTerm factor, int firstComponent, int componentCount,
        double expectedConstant, double expectedAlphaScale)
    {
        for (var component = firstComponent; component < firstComponent + componentCount; component++)
        {
            var constant = SceneBlendTerm.GetComponent(factor.Constant, component);
            var scale = SceneBlendTerm.GetComponent(factor.Scale, component);
            var alphaScale = 0d;
            if (factor.Input == SceneBlendInput.SourceAlphaSaturate && component == 3)
            {
                constant += scale;
            }
            else if (factor.Input == SceneBlendInput.SourceAlpha ||
                     (factor.Input == SceneBlendInput.SourceColor && component == 3))
            {
                alphaScale = scale;
            }
            else if (factor.Input != SceneBlendInput.Zero && scale != 0)
            {
                return false;
            }

            if (constant != expectedConstant || alphaScale != expectedAlphaScale)
            {
                return false;
            }
        }

        return true;
    }
}
