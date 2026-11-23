using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Retains source vertex-color routing, neutral scaling and independent alpha interpretation.</summary>
public sealed class SceneVertexColorUse
{
    /// <summary>Records shader interpretation without baking it into original vertex or attribute buffers.</summary>
    /// <param name="source">The material term receiving vertex RGB.</param>
    /// <param name="lighting">The active vertex-color lighting terms.</param>
    /// <param name="neutralScale">
    ///     Per-component multipliers applied after the declared attribute interpretation;
    ///     source values and color-space conversion remain separate.
    /// </param>
    /// <param name="useAlphaForOpacity">Whether vertex alpha affects opacity, independent of RGB routing.</param>
    /// <exception cref="ArgumentOutOfRangeException">An enum is undefined or a scale component is nonfinite.</exception>
    public SceneVertexColorUse(SceneVertexColorSource source, SceneVertexLightingMode lighting,
        Vector4 neutralScale, bool useAlphaForOpacity = true)
    {
        if (!Enum.IsDefined(source))
        {
            throw new ArgumentOutOfRangeException(nameof(source));
        }

        if (!Enum.IsDefined(lighting))
        {
            throw new ArgumentOutOfRangeException(nameof(lighting));
        }

        if (!float.IsFinite(neutralScale.X) || !float.IsFinite(neutralScale.Y) ||
            !float.IsFinite(neutralScale.Z) || !float.IsFinite(neutralScale.W))
        {
            throw new ArgumentOutOfRangeException(nameof(neutralScale));
        }

        Source = source;
        Lighting = lighting;
        NeutralScale = neutralScale;
        UseAlphaForOpacity = useAlphaForOpacity;
    }

    /// <summary>The source of material RGB terms.</summary>
    public SceneVertexColorSource Source { get; }

    /// <summary>The enabled lighting contributions.</summary>
    public SceneVertexLightingMode Lighting { get; }

    /// <summary>Exact finite component scaling; signed and HDR factors are not clamped.</summary>
    public Vector4 NeutralScale { get; }

    /// <summary>Whether vertex alpha affects opacity rather than only other source behavior.</summary>
    public bool UseAlphaForOpacity { get; }
}
