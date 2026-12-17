// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Reads an enabled blend together with an enabled alpha test as one blended draw with a cutoff.</summary>
/// <remarks>
///     <para>
///         <see cref="SceneMaterialAlphaSummary" /> gives no portable mode when blending and alpha testing are both
///         enabled. This rule reads the two parts separately through that summary and changes neither: the blend part
///         (the state with its test disabled) must be exact Blend, Additive or Subtractive, and the test part (the
///         state with its blend disabled) must give a mask cutoff, exact or converted by the summary's own rule. The
///         result is that mode with <see cref="SceneMaterial.BlendAlphaCutoff" />: a fragment whose effective alpha is
///         below the cutoff is discarded before blending, and a fragment at the cutoff blends.
///     </para>
///     <para>
///         A strict Greater test converts to the first single above its reference (Core's rule, the same normalized
///         cutoff the shader compares), and the source compare stays in the state. For Greater with a zero reference
///         that cutoff is the smallest subnormal single, which a GPU that flushes subnormal values can erase, so alpha
///         zero then passes. A source-over, additive or subtractive blend draws alpha zero as no change and inspection
///         already drops it, so this rule needs no separate compare. Where a strict compare at a zero reference
///         matters, as for a mask, the consumer compares alpha greater than zero explicitly instead of relying on the
///         converted cutoff.
///     </para>
/// </remarks>
public sealed class SceneNativeAlphaRule
{
    /// <summary>Creates a derivation result.</summary>
    /// <param name="mode">Blend, Additive or Subtractive when the rule applies, otherwise null.</param>
    /// <param name="cutoff">The blend cutoff when the rule applies, otherwise null.</param>
    /// <param name="isExact">Whether both parts are exact in the summary's normalized domain.</param>
    /// <param name="reason">The mapping result and any limitation.</param>
    private SceneNativeAlphaRule(SceneAlphaMode? mode, float? cutoff, bool isExact, string reason)
    {
        Mode = mode;
        Cutoff = cutoff;
        IsExact = isExact;
        Reason = reason;
    }

    /// <summary>Blend, Additive or Subtractive when the declared pair has this reading; null when it has none.</summary>
    public SceneAlphaMode? Mode { get; }

    /// <summary>The cutoff below which a blended fragment is discarded; null when the rule does not apply.</summary>
    public float? Cutoff { get; }

    /// <summary>Whether the blend part and the test part are both exact over normalized components.</summary>
    public bool IsExact { get; }

    /// <summary>Whether the reading needs the summary's explicit cutoff conversion of the test part.</summary>
    public bool RequiresConversion => Mode is not null && !IsExact;

    /// <summary>The mapping explanation, including why the rule does not apply.</summary>
    public string Reason { get; }

    /// <summary>Reads a declared state without guessing absent engine state; the state is never changed.</summary>
    /// <param name="state">The immutable source render state, or null when none is declared.</param>
    /// <returns>A constant-time result; only a state with blending and testing both enabled can have a mode.</returns>
    public static SceneNativeAlphaRule Derive(SceneRenderState? state)
    {
        if (state?.Blend is not { Enabled: true } blend || state.AlphaTest is not { Enabled: true } test)
        {
            return new SceneNativeAlphaRule(null, null, false,
                "The rule reads only a declared state whose blending and alpha testing are both enabled.");
        }

        var blendPart = SceneMaterialAlphaSummary.Derive(new SceneRenderState(blend,
            new SceneAlphaTest(test.Compare, test.Reference, test.RawReference, false)));
        if (blendPart is not
            { Mode: SceneAlphaMode.Blend or SceneAlphaMode.Additive or SceneAlphaMode.Subtractive, IsExact: true })
        {
            return new SceneNativeAlphaRule(null, null, false,
                $"The blend part is not exact Blend, Additive or Subtractive: {blendPart.Reason}");
        }

        var testPart = SceneMaterialAlphaSummary.Derive(new SceneRenderState(
            new SceneBlendState(blend.ColorEquation, blend.AlphaEquation, false), test));
        if (testPart is not { Mode: SceneAlphaMode.Mask, Cutoff: { } cutoff })
        {
            return new SceneNativeAlphaRule(null, null, false, $"The test part has no mask cutoff: {testPart.Reason}");
        }

        return new SceneNativeAlphaRule(blendPart.Mode, cutoff, testPart.IsExact,
            testPart.IsExact
                ? $"The enabled {blendPart.Mode} blend discards fragments below the test's exact cutoff."
                : $"The enabled {blendPart.Mode} blend discards fragments below a converted cutoff. {testPart.Reason}");
    }
}
