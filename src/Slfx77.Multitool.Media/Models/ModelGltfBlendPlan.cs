using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Retains the RGB equation represented by transmission and emission; framebuffer alpha remains separate.</summary>
/// <param name="Source">The contribution from source RGB.</param>
/// <param name="Destination">The multiplier on background RGB.</param>
/// <param name="ClampsOutput">Whether the original equation clamps the final RGB sum.</param>
internal sealed record ModelGltfBlendPlan(
    ModelGltfBlendSourceTerm Source,
    ModelGltfBlendDestinationTerm Destination,
    bool ClampsOutput)
{
    /// <summary>Recognizes the approved normalized affine blend families without simplifying arbitrary factors.</summary>
    /// <param name="material">The original material, including its exact source blend and alpha test.</param>
    /// <returns>A metadata recipe, or null when another alpha path must admit the material.</returns>
    internal static ModelGltfBlendPlan? TryCreate(SceneMaterial material)
    {
        if (material.Source is null && material.RenderState is null && material.AlphaMode == SceneAlphaMode.Additive)
        {
            return new ModelGltfBlendPlan(ModelGltfBlendSourceTerm.ColorTimesAlpha, ModelGltfBlendDestinationTerm.One,
                false);
        }

        if (material.RenderState is not { Blend.Enabled: true, AlphaTest.Enabled: false } state ||
            state.Blend.ColorEquation.Operation != SceneBlendOperation.Add)
        {
            return null;
        }

        var equation = state.Blend.ColorEquation;
        var source = SourceTerm(equation.SourceFactor);
        var destination = DestinationTerm(equation.DestinationFactor);
        if (source is null || destination is null)
        {
            return null;
        }

        // Ordinary opaque and source-alpha coverage have their existing exact transport path.
        if ((source == ModelGltfBlendSourceTerm.Color && destination == ModelGltfBlendDestinationTerm.Zero) ||
            (source == ModelGltfBlendSourceTerm.ColorTimesAlpha &&
             destination == ModelGltfBlendDestinationTerm.OneMinusAlpha))
        {
            return null;
        }

        return new ModelGltfBlendPlan(source.Value, destination.Value, equation.Clamp);
    }

    /// <summary>Identifies the source contribution from exact stored RGB coefficients.</summary>
    private static ModelGltfBlendSourceTerm? SourceTerm(SceneBlendTerm term)
    {
        if (Constant(term, 0))
        {
            return ModelGltfBlendSourceTerm.Zero;
        }

        if (Constant(term, 1))
        {
            return ModelGltfBlendSourceTerm.Color;
        }

        if (!Rgb(term.Constant, 0) || !Rgb(term.Scale, 1))
        {
            return null;
        }

        return term.Input switch
        {
            SceneBlendInput.SourceColor => ModelGltfBlendSourceTerm.ColorSquared,
            SceneBlendInput.SourceAlpha => ModelGltfBlendSourceTerm.ColorTimesAlpha,
            _ => null
        };
    }

    /// <summary>Identifies the background multiplier without treating framebuffer alpha as RGB.</summary>
    private static ModelGltfBlendDestinationTerm? DestinationTerm(SceneBlendTerm term)
    {
        if (Constant(term, 0))
        {
            return ModelGltfBlendDestinationTerm.Zero;
        }

        if (Constant(term, 1))
        {
            return ModelGltfBlendDestinationTerm.One;
        }

        if (Rgb(term.Constant, 0) && Rgb(term.Scale, 1) && term.Input == SceneBlendInput.SourceColor)
        {
            return ModelGltfBlendDestinationTerm.Color;
        }

        if (Rgb(term.Constant, 1) && Rgb(term.Scale, -1) && term.Input == SceneBlendInput.SourceAlpha)
        {
            return ModelGltfBlendDestinationTerm.OneMinusAlpha;
        }

        return null;
    }

    /// <summary>Tests whether an affine term is exactly a scalar RGB constant.</summary>
    private static bool Constant(SceneBlendTerm term, float value)
    {
        return Rgb(term.Constant, value) && (Rgb(term.Scale, 0) || term.Input == SceneBlendInput.Zero);
    }

    /// <summary>Compares RGB only; the independent alpha equation is never inferred from these values.</summary>
    private static bool Rgb(Vector4 value, float expected)
    {
        return value.X == expected && value.Y == expected && value.Z == expected;
    }
}
