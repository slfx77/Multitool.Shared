# SPDX-License-Identifier: 0BSD
"""Display blend for the Multitool Blender importer."""

import math

from .closures import _add_closures, _emission_closure, _mix_closures, _principled_closure, _transparent_closure
from .contract import PackageError
from .sampler_groups import _srgb_decode_channel, _srgb_decode_value, _srgb_encode_channel, _srgb_encode_value
from .shader_graph import (
    DISPLAY_FAMILIES, DISPLAY_FIT_KINDS, DISPLAY_LIT_FACTOR_MAXIMUM, DISPLAY_LIT_FORMS, _add_f,
    _as_components, _clamp_f, _is_socket, _max_f, _min_f, _mul_f, _sub_f,
)
from .values import _enum


# ---------------------------------------------------------------------------
# Display-space blend: a render-state equation drawn as a fit of the source's display-encoded result
# ---------------------------------------------------------------------------
#
# Gamebryo writes clamp(k0 + k1 * Cd) per channel on display-encoded values (k0 the source term, k1 the destination
# factor: the compiled polynomials evaluated on the display source); Blender composites E + T * lin(Cd) in scene-linear
# light and cannot read Cd. The writer chooses a fit of E and T from display-space k0 and k1 and states it in
# renderState.blend.display (C# BlendDisplayApproximation); this section draws it exactly, per channel, the way the
# display-blend probe's variant drew it in Blender 5.1 (both engines within 1/255 of display_blend_math). Constants fold
# in Python; sockets become Math nodes; the sRGB curves are the mt_srgb_encode / mt_srgb_decode channel chains.


def _display_number(entry, member, what, minimum=None, maximum=None, above=None):
    """A required finite number of a display record, range-checked."""
    value = entry.get(member)
    if value is None or isinstance(value, bool) or not isinstance(value, (int, float)):
        raise PackageError("The blend display %s lacks the number '%s'." % (what, member))
    number = float(value)
    if (not math.isfinite(number) or (minimum is not None and number < minimum)
            or (maximum is not None and number > maximum) or (above is not None and number <= above)):
        raise PackageError("The blend display %s's '%s' is out of range: %r." % (what, member, value))
    return number


def _display_record(display, material_name):
    """Validate renderState.blend.display and return it normalized: {family, fit, bound, lit}.

    Every enabled affine render-state blend carries one (the writer decides, the importer draws); a missing or
    malformed record is a PackageError, never a silent fallback to another graph.
    """
    if not isinstance(display, dict):
        raise PackageError("Material '%s': an enabled affine render-state blend has no display record." % material_name)
    family = _enum(display.get("family"), DISPLAY_FAMILIES, what="blend display family")
    fit_entry = display.get("fit")
    if not isinstance(fit_entry, dict):
        raise PackageError("Material '%s': the blend display record has no fit." % material_name)
    form = _enum(fit_entry.get("kind"), DISPLAY_FIT_KINDS, what="blend display fit")
    fit = {"kind": form}
    if form == "one":
        fit["xa"] = _display_number(fit_entry, "xa", "fit", 0.0, 1.0)
    elif form in ("two", "anchored"):
        fit["x1"] = _display_number(fit_entry, "x1", "fit", 0.0, 1.0)
        fit["x2"] = _display_number(fit_entry, "x2", "fit", maximum=1.0, above=fit["x1"])
        fit["tmax"] = _display_number(fit_entry, "tmax", "fit", above=0.0)
        if form == "anchored":
            fit["frac"] = _display_number(fit_entry, "frac", "fit", 0.0)
            fit["guard"] = _display_number(fit_entry, "guard", "fit", above=0.0)
    lit = None
    lit_entry = display.get("lit")
    if lit_entry is not None:
        if not isinstance(lit_entry, dict):
            raise PackageError("Material '%s': the blend display lit curve is not an object." % material_name)
        shape = _enum(lit_entry.get("form"), DISPLAY_LIT_FORMS, what="blend display lit form")
        lit = {"form": shape}
        if shape == "power":
            lit["p"] = _display_number(lit_entry, "p", "lit curve", above=0.0)
        elif shape == "scaledPower":
            lit["s"] = _display_number(lit_entry, "s", "lit curve", 0.0)
            lit["p"] = _display_number(lit_entry, "p", "lit curve", above=0.0)
            lit["mmax"] = _display_number(lit_entry, "mmax", "lit curve", 0.0, DISPLAY_LIT_FACTOR_MAXIMUM)
            lit["q"] = _display_number(lit_entry, "q", "lit curve", 0.0)
            lit["r"] = _display_number(lit_entry, "r", "lit curve", above=0.0)
            lit["tmax"] = _display_number(lit_entry, "tmax", "lit curve", 0.0)
        elif shape == "constant":
            lit["m"] = _display_number(lit_entry, "m", "lit curve", 0.0, DISPLAY_LIT_FACTOR_MAXIMUM)
            lit["tau"] = _display_number(lit_entry, "tau", "lit curve", 0.0)
        else:
            # linear: m(As) = (m + mAlpha As)^p within [0, 2] and tau(As) = (tau + tauAlpha As)^p over As in [0, 1], both
            # bases at least 0; the bases are affine in As and p is positive, so the endpoints bound them
            for member in ("m", "mAlpha", "tau", "tauAlpha"):
                lit[member] = _display_number(lit_entry, member, "lit curve")
            lit["p"] = _display_number(lit_entry, "p", "lit curve", above=0.0)
            ends = (lit["m"], lit["m"] + lit["mAlpha"])
            # max(ends)^p > 2 compared through logarithms, so a huge exponent is refused rather than overflowing
            if min(ends) < 0.0 or (max(ends) > 0.0 and lit["p"] * math.log(max(ends)) > math.log(DISPLAY_LIT_FACTOR_MAXIMUM)):
                raise PackageError("Material '%s': the linear lit curve's m leaves [0, %g]: bases %r, exponent %r." % (
                    material_name, DISPLAY_LIT_FACTOR_MAXIMUM, ends, lit["p"]))
            if min(lit["tau"], lit["tau"] + lit["tauAlpha"]) < 0.0:
                raise PackageError("Material '%s': the linear lit curve's tau is negative." % material_name)
        lit["bound"] = _display_number(lit_entry, "bound", "lit curve", 0.0)
    return {"family": family, "fit": fit, "bound": _display_number(display, "bound", "record", 0.0), "lit": lit}


def _nonzero(value):
    """Whether a pipeline scalar can be nonzero: a socket, or a nonzero constant."""
    return _is_socket(value) or float(value) != 0.0


def _div_f(g, a, b):
    """Blender's DIVIDE, a / b and 0 where b is 0; constants fold."""
    if not _is_socket(a) and not _is_socket(b):
        return float(a) / float(b) if float(b) != 0.0 else 0.0
    if not _is_socket(b) and float(b) == 1.0:
        return a
    return g.math("DIVIDE", a, b)


def _pow_f(g, base, exponent):
    """POWER on a nonnegative base; constants fold, an exponent of one is the base."""
    if not _is_socket(base) and not _is_socket(exponent):
        return math.pow(max(float(base), 0.0), float(exponent))
    if not _is_socket(exponent) and float(exponent) == 1.0:
        return base
    return g.math("POWER", base, exponent)


def _clamp_range_f(g, value, low, high):
    """Clamp to [low, high] (a MINMAX Clamp node for a socket; its bounds are plain float inputs)."""
    if not _is_socket(value):
        return min(float(high), max(float(low), float(value)))
    node = g.node("ShaderNodeClamp", "clamp")
    node.clamp_type = "MINMAX"
    g.link(value, node.inputs["Value"])
    node.inputs["Min"].default_value = float(low)
    node.inputs["Max"].default_value = float(high)
    return node.outputs["Result"]


def _srgb_encode_f(g, x):
    """One channel of mt_srgb_encode: the Math-node chain for a socket, the Python mirror for a constant."""
    return _srgb_encode_channel(g, x) if _is_socket(x) else _srgb_encode_value(x)


def _srgb_decode_f(g, x):
    """One channel of mt_srgb_decode: the Math-node chain for a socket, the Python mirror for a constant."""
    return _srgb_decode_channel(g, x) if _is_socket(x) else _srgb_decode_value(x)


def _poly_f(g, terms, s, s_a):
    """c0 + c1*S + c2*Sa + c3*S*S + c4*S*Sa for one channel; zero coefficients add no node."""
    c0, c1, c2, c3, c4 = (float(term) for term in terms)
    result = c0
    if c1:
        result = _add_f(g, result, _mul_f(g, c1, s))
    if c2:
        result = _add_f(g, result, _mul_f(g, c2, s_a))
    if c3:
        result = _add_f(g, result, _mul_f(g, c3, _mul_f(g, s, s)))
    if c4:
        result = _add_f(g, result, _mul_f(g, c4, _mul_f(g, s, s_a)))
    return result


def _value_node(g, value):
    """A Value node carrying a constant (how a color component outside [0, 1] reaches a color input)."""
    node = g.node("ShaderNodeValue", "value")
    node.outputs[0].default_value = float(value)
    return node.outputs[0]


def _separate_color(g, rgb):
    """(R, G, B) scalars of an RGB value: constants fold, a socket goes through a Separate Color node."""
    if not _is_socket(rgb):
        return _as_components(rgb, 3)
    node = g.node("ShaderNodeSeparateColor", "separate_color")
    node.mode = "RGB"
    g.link(rgb, node.inputs["Color"])
    return node.outputs["Red"], node.outputs["Green"], node.outputs["Blue"]


def _display_color(g, values):
    """An RGB value for an Emission or Transparent BSDF color from three scalars.

    THE RULE (display_blend_constants.json importerRules; probe 2026-09-27): a color component above 1 (or below 0) is
    never a socket default, because whether Blender stores and composites one is not established; such a constant
    arrives through a Value node into a Combine Color, the path the probe's linked sentinels measured unclamped in both
    engines. A color of constants within [0, 1] stays a default.
    """
    values = [value if _is_socket(value) or 0.0 <= float(value) <= 1.0 else _value_node(g, value) for value in values]
    if not any(_is_socket(value) for value in values):
        return tuple(float(value) for value in values)
    node = g.node("ShaderNodeCombineColor", "combine_color")
    node.mode = "RGB"
    for value, name in zip(values, ("Red", "Green", "Blue")):
        g.plug(value, node.inputs[name])
    return node.outputs["Color"]


def _display_fit_channel(g, fit, emission_terms, transmission_terms, s_linear, alpha):
    """(E, T) of one channel: the display fit on the compiled terms (display_blend_math.fit_terms, node for node).

    Sd = clamp(encode(S)) and a = clamp(Sa) (the UNORM target saturates the source), k0 = poly(E terms, Sd, a),
    k1 = poly(T terms, Sd, a);
      exact     E = decode(clamp(k0)) (E = clamp(S) when k0 is Sd itself), T = k1
      one       E = max(decode(clamp(k0 + xa)) - lin(xa), 0), T = 1
      two       Y_i = decode(clamp(k0 + k1 x_i)), T = clamp((Y2 - Y1) / (lin(x2) - lin(x1)), 0, tmax), E = max(Y1 - T lin(x1), 0)
      anchored  as two with x2 -> max(min(x2, x1 + frac max((1 - k0) / k1 - x1, 0)), x1 + guard), the saturation point a
                safe divide (0 where k1 is 0) and the node decoded in the graph.
    """
    form = fit["kind"]
    exact_source = form == "exact" and [float(term) for term in emission_terms] == [0.0, 1.0, 0.0, 0.0, 0.0]
    read = (transmission_terms,) if exact_source else (emission_terms, transmission_terms)
    # the encoded source and the clamped alpha only where a term reads them, so no unused node is built
    sd = _clamp_f(g, _srgb_encode_f(g, s_linear)) if any(float(terms[i]) != 0.0 for terms in read for i in (1, 3, 4)) else 0.0
    a = _clamp_f(g, alpha) if any(float(terms[i]) != 0.0 for terms in read for i in (2, 4)) else 0.0
    k1 = _poly_f(g, transmission_terms, sd, a)
    if exact_source:
        return _clamp_f(g, s_linear), k1
    k0 = _poly_f(g, emission_terms, sd, a)
    if form == "exact":
        return _srgb_decode_f(g, _clamp_f(g, k0)), k1
    if form == "one":
        xa = fit["xa"]
        return _max_f(g, _sub_f(g, _srgb_decode_f(g, _clamp_f(g, _add_f(g, k0, xa))), _srgb_decode_value(xa)), 0.0), 1.0
    x1, x2, tmax = fit["x1"], fit["x2"], fit["tmax"]
    node1 = _srgb_decode_value(x1)
    y1 = _srgb_decode_f(g, _clamp_f(g, _add_f(g, k0, _mul_f(g, k1, x1))))
    if form == "two":
        y2 = _srgb_decode_f(g, _clamp_f(g, _add_f(g, k0, _mul_f(g, k1, x2))))
        transmission = _clamp_range_f(g, _mul_f(g, _sub_f(g, y2, y1), 1.0 / (_srgb_decode_value(x2) - node1)), 0.0, tmax)
    else:
        saturation = _div_f(g, _sub_f(g, 1.0, k0), k1)
        node2 = _max_f(g, _min_f(g, x2, _add_f(g, x1, _mul_f(g, fit["frac"], _max_f(g, _sub_f(g, saturation, x1), 0.0)))),
                       x1 + fit["guard"])
        y2 = _srgb_decode_f(g, _clamp_f(g, _add_f(g, k0, _mul_f(g, k1, node2))))
        transmission = _clamp_range_f(g, _div_f(g, _sub_f(g, y2, y1), _sub_f(g, _srgb_decode_f(g, node2), node1)), 0.0, tmax)
    emission = _max_f(g, _sub_f(g, y1, _mul_f(g, transmission, node1)), 0.0)
    return emission, transmission


def _display_lit_factors(g, lit, alpha):
    """(m, tau) of a lit curve at the clamped source alpha (display_blend_math.lit_terms); the linear form is
    (m + mAlpha a)^p, (tau + tauAlpha a)^p, a zero coefficient adding no node and an exponent of 1 no POWER node."""
    a = _clamp_f(g, alpha)
    shape = lit["form"]
    if shape == "power":
        return _pow_f(g, a, lit["p"]), _pow_f(g, _sub_f(g, 1.0, a), lit["p"])
    if shape == "scaledPower":
        factor = _min_f(g, lit["mmax"], _mul_f(g, lit["s"], _pow_f(g, a, lit["p"])))
        transmission = _min_f(g, lit["tmax"], _add_f(g, 1.0, _mul_f(g, lit["q"], _pow_f(g, a, lit["r"]))))
        return factor, transmission
    if shape == "linear":
        factor = _add_f(g, lit["m"], _mul_f(g, lit["mAlpha"], a)) if lit["mAlpha"] else lit["m"]
        transmission = _add_f(g, lit["tau"], _mul_f(g, lit["tauAlpha"], a)) if lit["tauAlpha"] else lit["tau"]
        return _pow_f(g, factor, lit["p"]), _pow_f(g, transmission, lit["p"])
    return lit["m"], lit["tau"]


def _scaled_closure(g, factor, closure):
    """factor * closure for a factor in [0, 1] (Mix Shader against no closure); None when the factor is the constant 0."""
    if not _is_socket(factor):
        if float(factor) == 0.0:
            return None
        if float(factor) == 1.0:
            return closure
    return _mix_closures(g, factor, None, closure)


def _display_blend_route(lit, display):
    """The route _display_blend_closure draws: ``display-lit`` for a lit surface whose record carries a lit curve,
    ``display-lit-fallback`` for a lit surface without one, ``display`` for an unlit surface (the harness reads it too)."""
    if not lit:
        return "display"
    return "display-lit" if display.get("lit") is not None else "display-lit-fallback"


def _display_blend_closure(g, surface, unlit_color, emission_terms, transmission_terms, display, record):
    """Draw an enabled affine render-state blend as the display fit its package record declares (design 4.4, set B).

    A lit surface whose record carries a lit curve (a tabulated one, or the generic linear curve of any other lit-scaled
    equation, raised to its exponent) draws E = m(As) times the lit closure, through two Mix Shader factors min(m, 1) and clamp(m - 1, 0, 1)
    (so m reaches 2), plus a Transparent BSDF of tau(As); the curve is blind to the lit color (route ``display-lit``).
    Every other surface draws the fit per channel from the unlit color (route
    ``display``, or ``display-lit-fallback`` for a lit surface without a curve, whose lighting the admission reports
    lost unless the source term is identically zero). A transmission above 1 reaches the Transparent BSDF through Value
    nodes or Math-node outputs, never as a socket default. The record gains the route; ``display`` already holds the
    package's display record verbatim.
    """
    alpha = surface.alpha
    lit = display["lit"]
    route = _display_blend_route(surface.lit, display)
    if route == "display-lit":
        factor, tau = _display_lit_factors(g, lit, alpha)
        emission = None
        if _nonzero(factor):
            principled = _principled_closure(g, surface)
            emission = _add_closures(g, _scaled_closure(g, _clamp_f(g, factor), principled),
                                     _scaled_closure(g, _clamp_f(g, _sub_f(g, factor, 1.0)), principled))
        transmission = [tau, tau, tau]
    else:
        reads_color = any(float(terms[channel][i]) != 0.0 for terms in (emission_terms, transmission_terms)
                          for channel in range(3) for i in (1, 3, 4))
        channels = _separate_color(g, unlit_color) if reads_color else (0.0, 0.0, 0.0)
        emissions, transmission = [], []
        for channel in range(3):
            value, weight = _display_fit_channel(g, display["fit"], emission_terms[channel], transmission_terms[channel],
                                                 channels[channel], alpha)
            emissions.append(value)
            transmission.append(weight)
        emission = None
        if any(_nonzero(value) for value in emissions):
            emission = _emission_closure(g, _display_color(g, emissions), "blend_emission")
    transparent = None
    if any(_nonzero(weight) for weight in transmission):
        transparent = _transparent_closure(g, _display_color(g, transmission))
    record["route"] = route
    record["transmissionReadsSourceColor"] = any(
        term[1] != 0.0 or term[3] != 0.0 or term[4] != 0.0 for term in transmission_terms[:3])
    closure = _add_closures(g, emission, transparent)
    return closure if closure is not None else _emission_closure(g, (0.0, 0.0, 0.0), "blend_black")
