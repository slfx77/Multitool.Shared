// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Compiles a declared blend state into per-component source terms and destination factors, and classifies it.</summary>
/// <remarks>
///     The structural pass splits each component into the source-only term E and the destination factor T of
///     <c>E + T·Cd</c>. An affine state is then judged in display space by <see cref="BlendDisplayApproximation" />:
///     Gamebryo
///     evaluates these same polynomials on display-encoded values, while Blender composites in scene-linear light, so a
///     same-space algebraic bound (which called 73/255 errors zero) is never reported.
/// </remarks>
internal static class BlendGraphCompiler
{
    /// <summary>Compiles both equations and classifies the state; a disabled state is not compiled.</summary>
    /// <param name="blend">The declared blend state.</param>
    /// <returns>The recipe with its class and, for an affine state, its display-space fit.</returns>
    /// <exception cref="ArgumentNullException">The state is null.</exception>
    public static BlendMaterialRecipe Compile(SceneBlendState blend)
    {
        ArgumentNullException.ThrowIfNull(blend);
        var emission = new BlendGraphTerm[4];
        var transmission = new BlendGraphTerm[4];
        var worst = BlendGraphClass.Affine;
        for (var component = 0; component < 4; component++)
        {
            var equation = component == 3 ? blend.AlphaEquation : blend.ColorEquation;
            var status = CompileComponent(equation, component, out emission[component], out transmission[component]);
            worst = Worse(worst, status);
        }

        var display = worst == BlendGraphClass.Affine
            ? BlendDisplayApproximation.For(blend.ColorEquation, emission, transmission)
            : null;
        return new BlendMaterialRecipe(worst, Array.AsReadOnly(emission), Array.AsReadOnly(transmission), display);
    }

    /// <summary>Splits one component of an equation into the source-only emission and the destination coefficient.</summary>
    /// <param name="equation">The declared equation.</param>
    /// <param name="component">The zero-based RGBA component.</param>
    /// <param name="emission">The compiled emission term.</param>
    /// <param name="transmission">The compiled transmission term before clamping.</param>
    /// <returns>Affine when the component is affine in the destination, otherwise the disqualifying class.</returns>
    private static BlendGraphClass CompileComponent(SceneBlendEquation equation, int component,
        out BlendGraphTerm emission, out BlendGraphTerm transmission)
    {
        emission = BlendGraphTerm.Zero;
        transmission = BlendGraphTerm.Zero;
        double sourceSign, destinationSign;
        switch (equation.Operation)
        {
            case SceneBlendOperation.Add:
                sourceSign = 1;
                destinationSign = 1;
                break;
            case SceneBlendOperation.Subtract:
                sourceSign = 1;
                destinationSign = -1;
                break;
            case SceneBlendOperation.ReverseSubtract:
                sourceSign = -1;
                destinationSign = 1;
                break;
            default:
                return BlendGraphClass.NonAffine;
        }

        var sourceConstant = Component(equation.SourceFactor.Constant, component);
        var sourceScale = Component(equation.SourceFactor.Scale, component);
        var destinationConstant = Component(equation.DestinationFactor.Constant, component);
        var destinationScale = Component(equation.DestinationFactor.Scale, component);

        // Source term: S_c × (Ks + Ms × input).
        var e = new BlendGraphTerm(0, sourceSign * sourceConstant, 0, 0, 0);
        var t = new BlendGraphTerm(destinationSign * destinationConstant, 0, 0, 0, 0);
        if (sourceScale != 0)
        {
            switch (equation.SourceFactor.Input)
            {
                case SceneBlendInput.Zero:
                    break;
                case SceneBlendInput.SourceColor:
                    e = e with { SourceColorSquared = e.SourceColorSquared + sourceSign * sourceScale };
                    break;
                case SceneBlendInput.SourceAlpha:
                    e = e with { SourceColorAlpha = e.SourceColorAlpha + sourceSign * sourceScale };
                    break;
                case SceneBlendInput.DestinationColor:
                    t = t with { SourceColor = t.SourceColor + sourceSign * sourceScale };
                    break;
                case SceneBlendInput.SourceAlphaSaturate when component == 3:
                    e = e with { SourceColor = e.SourceColor + sourceSign * sourceScale };
                    break;
                default:
                    return BlendGraphClass.DestinationAlpha;
            }
        }

        // Destination term: D_c × (Kd + Md × input).
        if (destinationScale != 0)
        {
            switch (equation.DestinationFactor.Input)
            {
                case SceneBlendInput.Zero:
                    break;
                case SceneBlendInput.SourceColor:
                    t = t with { SourceColor = t.SourceColor + destinationSign * destinationScale };
                    break;
                case SceneBlendInput.SourceAlpha:
                    t = t with { SourceAlpha = t.SourceAlpha + destinationSign * destinationScale };
                    break;
                case SceneBlendInput.DestinationColor:
                    return BlendGraphClass.NonAffine;
                case SceneBlendInput.SourceAlphaSaturate when component == 3:
                    t = t with { Constant = t.Constant + destinationSign * destinationScale };
                    break;
                default:
                    return BlendGraphClass.DestinationAlpha;
            }
        }

        emission = e;
        transmission = t;
        return BlendGraphClass.Affine;
    }

    /// <summary>Reads one component of a vector as a double.</summary>
    /// <param name="value">The vector.</param>
    /// <param name="component">The zero-based RGBA component.</param>
    /// <returns>The component.</returns>
    private static double Component(Vector4 value, int component)
    {
        return component switch
        {
            0 => value.X,
            1 => value.Y,
            2 => value.Z,
            _ => value.W
        };
    }

    /// <summary>Chooses the more disqualifying of two classes, non-affine before destination alpha.</summary>
    /// <param name="current">The class so far.</param>
    /// <param name="candidate">The class of the next component.</param>
    /// <returns>The worse class.</returns>
    private static BlendGraphClass Worse(BlendGraphClass current, BlendGraphClass candidate)
    {
        if (current == BlendGraphClass.NonAffine || candidate == BlendGraphClass.NonAffine)
        {
            return BlendGraphClass.NonAffine;
        }

        if (current == BlendGraphClass.DestinationAlpha || candidate == BlendGraphClass.DestinationAlpha)
        {
            return BlendGraphClass.DestinationAlpha;
        }

        return BlendGraphClass.Affine;
    }
}
