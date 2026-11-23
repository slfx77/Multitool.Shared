// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Preserves named component-curve tension, continuity and bias without imposing a source-specific range.</summary>
public sealed class SceneTbcParameters
{
    /// <summary>Retains the exact finite parameters, including values outside minus one through one.</summary>
    /// <param name="tension">The source tension.</param>
    /// <param name="continuity">The source continuity; its position is not inferred from a file schema.</param>
    /// <param name="bias">The source bias.</param>
    /// <exception cref="ArgumentOutOfRangeException">A parameter is nonfinite.</exception>
    public SceneTbcParameters(float tension, float continuity, float bias)
    {
        if (!float.IsFinite(tension))
        {
            throw new ArgumentOutOfRangeException(nameof(tension));
        }

        if (!float.IsFinite(continuity))
        {
            throw new ArgumentOutOfRangeException(nameof(continuity));
        }

        if (!float.IsFinite(bias))
        {
            throw new ArgumentOutOfRangeException(nameof(bias));
        }

        Tension = tension;
        Continuity = continuity;
        Bias = bias;
    }

    /// <summary>The unchanged finite source tension.</summary>
    public float Tension { get; }

    /// <summary>The unchanged finite source continuity.</summary>
    public float Continuity { get; }

    /// <summary>The unchanged finite source bias.</summary>
    public float Bias { get; }
}
