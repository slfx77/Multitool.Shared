// SPDX-License-Identifier: 0BSD
namespace Slfx77.Multitool.Media.Blender;

/// <summary>One compiled per-component term of the Blender blend graph as a polynomial in the source color.</summary>
/// <param name="Constant">The constant contribution.</param>
/// <param name="SourceColor">The coefficient of the source component.</param>
/// <param name="SourceAlpha">The coefficient of the source alpha.</param>
/// <param name="SourceColorSquared">The coefficient of the source component squared.</param>
/// <param name="SourceColorAlpha">The coefficient of the source component times the source alpha.</param>
/// <remarks>The graph draws <c>E + T·Cd</c> with <c>T</c> clamped to [0, 1]; both <c>E</c> and <c>T</c> are
/// functions of the source color only and have this shape for every affine blend equation.</remarks>
internal readonly record struct BlendGraphTerm(double Constant, double SourceColor, double SourceAlpha,
    double SourceColorSquared, double SourceColorAlpha)
{
    /// <summary>The term that contributes nothing.</summary>
    public static BlendGraphTerm Zero => default;

    /// <summary>Evaluates the term for one source component and the source alpha.</summary>
    /// <param name="sourceComponent">The source value of the evaluated component.</param>
    /// <param name="sourceAlpha">The source alpha; equal to the component when alpha is evaluated.</param>
    /// <returns>The unclamped term value in double precision.</returns>
    public double Evaluate(double sourceComponent, double sourceAlpha) =>
        Constant + SourceColor * sourceComponent + SourceAlpha * sourceAlpha +
        SourceColorSquared * sourceComponent * sourceComponent + SourceColorAlpha * sourceComponent * sourceAlpha;
}
