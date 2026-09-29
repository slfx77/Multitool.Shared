// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender;

/// <summary>
///     One display-space blend fit: the form and parameters the importer draws per channel (design 4.4 with set B's
///     forms). Mirrors <c>display_blend_math.fit_terms</c> in BMT <c>tools/scripts/gate1a/blender</c>.
/// </summary>
/// <param name="Kind">The form.</param>
/// <param name="X1">
///     The first node in display units, for <see cref="BlendDisplayFitKind.TwoNode" /> and
///     <see cref="BlendDisplayFitKind.Anchored" />.
/// </param>
/// <param name="X2">The second node (the anchored node's cap) in display units, for the two-node forms.</param>
/// <param name="Xa">The one-node form's node in display units.</param>
/// <param name="Tmax">
///     The largest transmission the two-node forms draw; above one it reaches the Transparent BSDF through
///     Value nodes.
/// </param>
/// <param name="Frac">The anchored form's fraction of the way from <c>x1</c> to the saturation point.</param>
/// <param name="Guard">The anchored form's smallest node spacing <c>xs2 - x1</c> in display units.</param>
/// <remarks>Parameters a form does not use are null, so record equality compares exactly what the importer draws.</remarks>
internal sealed record BlendDisplayFit(
    BlendDisplayFitKind Kind,
    double? X1,
    double? X2,
    double? Xa,
    double? Tmax,
    double? Frac,
    double? Guard)
{
    /// <summary>The exact form, which carries no parameters.</summary>
    public static BlendDisplayFit Exact { get; } = new(BlendDisplayFitKind.Exact, null, null, null, null, null, null);

    /// <summary>Creates the one-node form.</summary>
    /// <param name="xa">The node in display units.</param>
    /// <returns>The fit.</returns>
    public static BlendDisplayFit OneNode(double xa)
    {
        return new BlendDisplayFit(BlendDisplayFitKind.OneNode, null, null, xa, null, null, null);
    }

    /// <summary>Creates the fixed two-node form.</summary>
    /// <param name="x1">The first node.</param>
    /// <param name="x2">The second node, above the first.</param>
    /// <param name="tmax">The largest transmission drawn.</param>
    /// <returns>The fit.</returns>
    public static BlendDisplayFit TwoNode(double x1, double x2, double tmax)
    {
        return new BlendDisplayFit(BlendDisplayFitKind.TwoNode, x1, x2, null, tmax, null, null);
    }

    /// <summary>Creates the saturation-anchored two-node form.</summary>
    /// <param name="x1">The first node.</param>
    /// <param name="x2">The cap of the anchored second node.</param>
    /// <param name="tmax">The largest transmission drawn.</param>
    /// <param name="frac">The fraction of the way from the first node to the saturation point.</param>
    /// <param name="guard">The smallest node spacing.</param>
    /// <returns>The fit.</returns>
    public static BlendDisplayFit Anchored(double x1, double x2, double tmax, double frac, double guard)
    {
        return new BlendDisplayFit(BlendDisplayFitKind.Anchored, x1, x2, null, tmax, frac, guard);
    }

    /// <summary>Evaluates the drawn emission and transmission of one channel from its display-space terms.</summary>
    /// <param name="k0">The source term on display-encoded values, <c>sf(Cs, As) · Cs</c>.</param>
    /// <param name="k1">The destination factor on display-encoded values, <c>df(Cs, As)</c>.</param>
    /// <returns>The scene-linear emission E and the transmission T the importer draws.</returns>
    /// <exception cref="InvalidOperationException">A parameter the form needs is missing.</exception>
    public (double Emission, double Transmission) Terms(double k0, double k1)
    {
        switch (Kind)
        {
            case BlendDisplayFitKind.Exact:
                return (BlendDisplaySrgb.Decode(Math.Clamp(k0, 0, 1)), k1);
            case BlendDisplayFitKind.OneNode:
            {
                var xa = Require(Xa);
                return (Math.Max(BlendDisplaySrgb.Decode(Math.Clamp(k0 + xa, 0, 1)) - BlendDisplaySrgb.Decode(xa), 0),
                    1);
            }
            default:
            {
                var x1 = Require(X1);
                var x2 = Require(X2);
                var tmax = Require(Tmax);
                if (Kind == BlendDisplayFitKind.Anchored)
                {
                    var saturation = k1 != 0 ? (1 - k0) / k1 : 0;
                    x2 = Math.Max(Math.Min(x2, x1 + Require(Frac) * Math.Max(saturation - x1, 0)), x1 + Require(Guard));
                }

                var node1 = BlendDisplaySrgb.Decode(x1);
                var y1 = BlendDisplaySrgb.Decode(Math.Clamp(k0 + k1 * x1, 0, 1));
                var y2 = BlendDisplaySrgb.Decode(Math.Clamp(k0 + k1 * x2, 0, 1));
                var transmission = Math.Clamp((y2 - y1) / (BlendDisplaySrgb.Decode(x2) - node1), 0, tmax);
                return (Math.Max(y1 - transmission * node1, 0), transmission);
            }
        }
    }

    /// <summary>Reads a parameter the form requires.</summary>
    /// <param name="value">The optional parameter.</param>
    /// <returns>Its value.</returns>
    /// <exception cref="InvalidOperationException">The parameter is missing.</exception>
    private double Require(double? value)
    {
        return value ??
               throw new InvalidOperationException(
                   FormattableString.Invariant($"The {Kind} display fit is missing a parameter."));
    }
}
