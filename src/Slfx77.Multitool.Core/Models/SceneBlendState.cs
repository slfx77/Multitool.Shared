using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Retains independent blend equations for RGB and alpha.</summary>
public sealed record SceneBlendState
{
    /// <summary>Creates separate color and alpha blending without inferring either equation from the other.</summary>
    /// <param name="colorEquation">The equation supplying the resulting RGB components.</param>
    /// <param name="alphaEquation">The equation supplying the resulting alpha component.</param>
    /// <param name="enabled">Whether blending is active; disabled declarations retain both equations.</param>
    /// <exception cref="ArgumentNullException">Either equation is null.</exception>
    public SceneBlendState(SceneBlendEquation colorEquation, SceneBlendEquation alphaEquation, bool enabled = true)
    {
        ArgumentNullException.ThrowIfNull(colorEquation);
        ArgumentNullException.ThrowIfNull(alphaEquation);
        ColorEquation = colorEquation;
        AlphaEquation = alphaEquation;
        Enabled = enabled;
    }

    /// <summary>The equation evaluated for the RGB output; its alpha output is unused.</summary>
    public SceneBlendEquation ColorEquation { get; }

    /// <summary>The equation evaluated for the alpha output; its RGB outputs are unused.</summary>
    public SceneBlendEquation AlphaEquation { get; }

    /// <summary>Whether blending is enabled; disabled state returns the source without applying either equation.</summary>
    public bool Enabled { get; }

    /// <summary>Evaluates RGB and alpha with their respective equations using the same source and destination.</summary>
    /// <param name="source">Finite source RGBA values in the intended blending domain.</param>
    /// <param name="destination">Finite destination RGBA values in the same domain.</param>
    /// <returns>RGB from the color equation and alpha from the alpha equation, or the unchanged source when disabled.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Either input color contains a nonfinite component.</exception>
    /// <exception cref="InvalidDataException">A used output is nonfinite or cannot be represented as a finite single.</exception>
    public Vector4 Evaluate(Vector4 source, Vector4 destination)
    {
        SceneBlendTerm.ValidateColor(source, nameof(source));
        SceneBlendTerm.ValidateColor(destination, nameof(destination));
        if (!Enabled)
        {
            return source;
        }

        return new Vector4(ColorEquation.EvaluateComponent(source, destination, 0),
            ColorEquation.EvaluateComponent(source, destination, 1),
            ColorEquation.EvaluateComponent(source, destination, 2),
            AlphaEquation.EvaluateComponent(source, destination, 3));
    }
}
