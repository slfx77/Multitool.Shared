// SPDX-License-Identifier: 0BSD
using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Compiles a declared blend state and bounds its emission plus transparent graph against the equations.</summary>
/// <remarks>The graph is <c>E + T·Cd</c> per component with <c>T</c> clamped to the Transparent BSDF domain [0, 1] and
/// <c>E</c> clamped at zero: negative emission is not treated as representable until the owner-run render probe (hop F)
/// shows Blender reproduces it. Polynomial extrema over normalized source RGBA establish a conservative upper bound
/// on the error introduced by emission, transmission and final-output clamping. Real Blender shading and values
/// outside the normalized domain require separate validation.</remarks>
internal static class BlendGraphCompiler
{
    /// <summary>Compiles both equations and classifies the graph; a disabled state is not compiled.</summary>
    /// <param name="blend">The declared blend state.</param>
    /// <returns>The recipe with its class and, for affine graphs, the established error bound.</returns>
    /// <exception cref="ArgumentNullException">The state is null.</exception>
    public static BlendMaterialRecipe Compile(SceneBlendState blend)
    {
        ArgumentNullException.ThrowIfNull(blend);
        var emission = new BlendGraphTerm[4];
        var transmission = new BlendGraphTerm[4];
        var worst = BlendGraphClass.Exact;
        for (var component = 0; component < 4; component++)
        {
            var equation = component == 3 ? blend.AlphaEquation : blend.ColorEquation;
            var status = CompileComponent(equation, component, out emission[component], out transmission[component]);
            worst = Worse(worst, status);
        }
        if (worst is BlendGraphClass.NonAffine or BlendGraphClass.DestinationAlpha)
            return new BlendMaterialRecipe(worst, Array.AsReadOnly(emission), Array.AsReadOnly(transmission), null);

        double error = 0;
        for (var component = 0; component < 4; component++)
        {
            var equation = component == 3 ? blend.AlphaEquation : blend.ColorEquation;
            var bound = ErrorBound(equation, component, emission[component], transmission[component]);
            if (!double.IsFinite(bound))
                return new BlendMaterialRecipe(BlendGraphClass.OutOfBound, Array.AsReadOnly(emission),
                    Array.AsReadOnly(transmission), null);
            error = Math.Max(error, bound);
        }
        var result = error == 0 ? BlendGraphClass.Exact
            : error <= BlendFidelityBounds.ColorMaximum ? BlendGraphClass.Approximated : BlendGraphClass.OutOfBound;
        return new BlendMaterialRecipe(result, Array.AsReadOnly(emission), Array.AsReadOnly(transmission), error);
    }

    /// <summary>Splits one component of an equation into the source-only emission and the destination coefficient.</summary>
    /// <param name="equation">The declared equation.</param>
    /// <param name="component">The zero-based RGBA component.</param>
    /// <param name="emission">The compiled emission term.</param>
    /// <param name="transmission">The compiled transmission term before clamping.</param>
    /// <returns>Exact when the component is affine in the destination, otherwise the disqualifying class.</returns>
    private static BlendGraphClass CompileComponent(SceneBlendEquation equation, int component,
        out BlendGraphTerm emission, out BlendGraphTerm transmission)
    {
        emission = BlendGraphTerm.Zero;
        transmission = BlendGraphTerm.Zero;
        double sourceSign, destinationSign;
        switch (equation.Operation)
        {
            case SceneBlendOperation.Add:
                sourceSign = 1; destinationSign = 1; break;
            case SceneBlendOperation.Subtract:
                sourceSign = 1; destinationSign = -1; break;
            case SceneBlendOperation.ReverseSubtract:
                sourceSign = -1; destinationSign = 1; break;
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
        return BlendGraphClass.Exact;
    }

    /// <summary>Bounds clamp changes by polynomial extrema and the triangle inequality for one component.</summary>
    /// <param name="equation">The declared equation.</param>
    /// <param name="component">The zero-based RGBA component.</param>
    /// <param name="emission">The compiled emission term.</param>
    /// <param name="transmission">The compiled transmission term before clamping.</param>
    /// <returns>A conservative maximum over normalized RGBA; zero proves the algebraic graph is unchanged.</returns>
    private static double ErrorBound(SceneBlendEquation equation, int component, BlendGraphTerm emission,
        BlendGraphTerm transmission)
    {
        var e = Range(emission, component == 3);
        var t = Range(transmission, component == 3);
        var sum = Range(new BlendGraphTerm(emission.Constant + transmission.Constant,
            emission.SourceColor + transmission.SourceColor, emission.SourceAlpha + transmission.SourceAlpha,
            emission.SourceColorSquared + transmission.SourceColorSquared,
            emission.SourceColorAlpha + transmission.SourceColorAlpha), component == 3);
        var outputMinimum = Math.Min(e.Minimum, sum.Minimum);
        var outputMaximum = Math.Max(e.Maximum, sum.Maximum);
        if (!equation.Clamp && (outputMinimum < -float.MaxValue || outputMaximum > float.MaxValue))
            return double.PositiveInfinity;
        var error = Math.Max(0, -e.Minimum) + Math.Max(0, Math.Max(-t.Minimum, t.Maximum - 1));
        if (equation.Clamp)
            error += Math.Max(0, Math.Max(-outputMinimum, outputMaximum - 1));
        return error;
    }

    /// <summary>Finds polynomial extrema: alpha endpoints suffice for RGB, and alpha equals source for the alpha channel.</summary>
    /// <param name="term">The polynomial, quadratic in source and affine in alpha.</param>
    /// <param name="alphaChannel">Whether alpha is the source variable rather than an independent variable.</param>
    /// <returns>The minimum and maximum over the normalized source domain.</returns>
    private static (double Minimum, double Maximum) Range(BlendGraphTerm term, bool alphaChannel)
    {
        if (alphaChannel)
            return QuadraticRange(term.Constant, term.SourceColor + term.SourceAlpha,
                term.SourceColorSquared + term.SourceColorAlpha);
        var zero = QuadraticRange(term.Constant, term.SourceColor, term.SourceColorSquared);
        var one = QuadraticRange(term.Constant + term.SourceAlpha,
            term.SourceColor + term.SourceColorAlpha, term.SourceColorSquared);
        return (Math.Min(zero.Minimum, one.Minimum), Math.Max(zero.Maximum, one.Maximum));
    }

    /// <summary>Checks endpoints and the single stationary point of a quadratic on the unit interval.</summary>
    /// <param name="constant">The constant term.</param>
    /// <param name="linear">The linear coefficient.</param>
    /// <param name="quadratic">The quadratic coefficient.</param>
    /// <returns>The established minimum and maximum, including an interior extremum when present.</returns>
    private static (double Minimum, double Maximum) QuadraticRange(double constant, double linear, double quadratic)
    {
        var atOne = constant + linear + quadratic;
        var minimum = Math.Min(constant, atOne);
        var maximum = Math.Max(constant, atOne);
        if (quadratic != 0)
        {
            var stationary = -linear / (2 * quadratic);
            if (stationary is > 0 and < 1)
            {
                var value = constant + stationary * (linear + stationary * quadratic);
                minimum = Math.Min(minimum, value);
                maximum = Math.Max(maximum, value);
            }
        }
        return (minimum, maximum);
    }

    /// <summary>Reads one component of a vector as a double.</summary>
    /// <param name="value">The vector.</param>
    /// <param name="component">The zero-based RGBA component.</param>
    /// <returns>The component.</returns>
    private static double Component(Vector4 value, int component) => component switch
    {
        0 => value.X,
        1 => value.Y,
        2 => value.Z,
        _ => value.W
    };

    /// <summary>Chooses the more disqualifying of two classes, non-affine before destination alpha.</summary>
    /// <param name="current">The class so far.</param>
    /// <param name="candidate">The class of the next component.</param>
    /// <returns>The worse class.</returns>
    private static BlendGraphClass Worse(BlendGraphClass current, BlendGraphClass candidate)
    {
        if (current == BlendGraphClass.NonAffine || candidate == BlendGraphClass.NonAffine) return BlendGraphClass.NonAffine;
        if (current == BlendGraphClass.DestinationAlpha || candidate == BlendGraphClass.DestinationAlpha) return BlendGraphClass.DestinationAlpha;
        return BlendGraphClass.Exact;
    }
}
