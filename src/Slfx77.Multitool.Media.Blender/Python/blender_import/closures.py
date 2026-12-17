# SPDX-License-Identifier: 0BSD
"""Closures for the Multitool Blender importer."""

import numpy as np

from .shader_graph import (
    _add_f, _add_rgb, _as_components, _broadcast, _clamp_rgb, _is_socket, _max_rgb, _mul_f, _mul_rgb,
    _scale_rgb, _sub_f,
)


# ---------------------------------------------------------------------------
# Closures: Principled, emission, blend graph, alpha test
# ---------------------------------------------------------------------------


def _principled_closure(g, surface):
    """A Principled BSDF carrying the lit surface; alpha is handled by the blend graph."""
    node = g.node("ShaderNodeBsdfPrincipled", "principled")
    g.plug(surface.base_rgb, node.inputs["Base Color"])
    g.plug(surface.metallic, node.inputs["Metallic"])
    g.plug(surface.roughness, node.inputs["Roughness"])
    g.plug(surface.transmission_weight, node.inputs["Transmission Weight"])
    if surface.has_clearcoat:
        g.plug(surface.coat_weight, node.inputs["Coat Weight"])
        g.plug(surface.coat_roughness, node.inputs["Coat Roughness"])
        node.inputs["Coat IOR"].default_value = 1.5
        node.inputs["Coat Tint"].default_value = (1.0, 1.0, 1.0, 1.0)
        if surface.coat_normal is not None:
            g.link(surface.coat_normal, node.inputs["Coat Normal"])
    # IndexOfRefraction 0 is the glTF effective-infinity convention.
    node.inputs["IOR"].default_value = 1000.0 if surface.ior == 0.0 else max(1.0, surface.ior)
    g.plug(surface.specular_level, node.inputs["Specular IOR Level"])
    g.plug(surface.specular_tint, node.inputs["Specular Tint"])
    node.inputs["Alpha"].default_value = 1.0
    g.plug(surface.emission, node.inputs["Emission Color"])
    node.inputs["Emission Strength"].default_value = 1.0
    if surface.normal is not None:
        g.link(surface.normal, node.inputs["Normal"])
    return node.outputs["BSDF"]


def _emission_closure(g, color, name):
    """An Emission shader of strength 1 carrying an exact linear color."""
    node = g.node("ShaderNodeEmission", name)
    g.plug(color, node.inputs["Color"])
    node.inputs["Strength"].default_value = 1.0
    return node.outputs["Emission"]


def _transparent_closure(g, color):
    """A Transparent BSDF passing the destination through ``color``."""
    node = g.node("ShaderNodeBsdfTransparent", "transparent")
    g.plug(color, node.inputs["Color"])
    return node.outputs["BSDF"]


def _add_closures(g, first, second):
    """Add Shader of two optional closures."""
    if first is None:
        return second
    if second is None:
        return first
    node = g.node("ShaderNodeAddShader", "add")
    g.link(first, node.inputs[0])
    g.link(second, node.inputs[1])
    return node.outputs["Shader"]


def _mix_closures(g, factor, first, second):
    """Mix Shader: (1 - factor) * first + factor * second; an absent closure contributes nothing."""
    node = g.node("ShaderNodeMixShader", "mix")
    g.plug(factor, node.inputs["Fac"])
    if first is not None:
        g.link(first, node.inputs[1])
    if second is not None:
        g.link(second, node.inputs[2])
    return node.outputs["Shader"]


def _poly_rgb(g, terms, s_rgb, s_a):
    """c0 + c1*S + c2*Sa + c3*S*S + c4*S*Sa per RGB channel; ``terms`` holds three 5-term lists."""
    c0, c1, c2, c3, c4 = (tuple(terms[channel][power] for channel in range(3)) for power in range(5))
    result = c0
    if any(c1):
        result = _add_rgb(g, result, _mul_rgb(g, c1, s_rgb))
    if any(c2):
        result = _add_rgb(g, result, _mul_rgb(g, c2, _broadcast(g, s_a)))
    if any(c3):
        result = _add_rgb(g, result, _mul_rgb(g, c3, _mul_rgb(g, s_rgb, s_rgb)))
    if any(c4):
        result = _add_rgb(g, result, _mul_rgb(g, c4, _scale_rgb(g, s_rgb, s_a)))
    return result


def _uniform_source_scale(terms):
    """(k0, k1) when E = S * (k0 + k1 * Sa) with one k for R, G and B, else None."""
    rgb = terms[:3]
    if any(term[0] != 0.0 or term[2] != 0.0 or term[3] != 0.0 for term in rgb):
        return None
    if len({term[1] for term in rgb}) != 1 or len({term[4] for term in rgb}) != 1:
        return None
    return rgb[0][1], rgb[0][4]


def _blend_closure(g, surface, unlit_color, emission_terms, transmission_terms, record):
    """Draw a PORTABLE alpha mode (Blend or Additive, glTF semantics) as E + clamp(T) * Cd in linear light.

    Only a material without an enabled affine render-state blend comes here: glTF defines its Blend and Additive modes
    on linear values, so the emission term plus a Transparent BSDF is their own semantics (a render-state blend is the
    source framebuffer's display-encoded equation and goes through _display_blend_closure instead). An unlit surface's
    source color is a value, so E is an exact Emission. A lit surface keeps its lighting when E is the lit closure scaled
    by k(Sa) within [0, 1] (Mix Shader); otherwise E falls back to the unlit color and the record says so. T reads the
    unlit color when it depends on the source color.
    """
    alpha = surface.alpha
    emission = None
    route = "unlit-emission"
    scale = _uniform_source_scale(emission_terms) if surface.lit else None
    if surface.lit and scale is not None and 0.0 <= min(scale[0], scale[0] + scale[1]) \
            and max(scale[0], scale[0] + scale[1]) <= 1.0:
        route = "lit-scaled"
        factor = _add_f(g, scale[0], _mul_f(g, alpha, scale[1]))
        if _is_socket(factor) or float(factor) != 0.0:
            lit = _principled_closure(g, surface)
            emission = lit if not _is_socket(factor) and float(factor) == 1.0 else _mix_closures(g, factor, None, lit)
    else:
        if surface.lit:
            route = "lit-emission-fallback"
        value = _max_rgb(g, _poly_rgb(g, emission_terms[:3], unlit_color, alpha), (0.0, 0.0, 0.0))
        if _is_socket(value) or any(component != 0.0 for component in _as_components(value, 3)):
            emission = _emission_closure(g, value, "blend_emission")
    transmission = _clamp_rgb(g, _poly_rgb(g, transmission_terms[:3], unlit_color, alpha))
    record["route"] = route
    record["transmissionReadsSourceColor"] = any(
        term[1] != 0.0 or term[3] != 0.0 or term[4] != 0.0 for term in transmission_terms[:3])
    transparent = None
    if _is_socket(transmission) or any(component != 0.0 for component in transmission):
        transparent = _transparent_closure(g, transmission)
    closure = _add_closures(g, emission, transparent)
    return closure if closure is not None else _emission_closure(g, (0.0, 0.0, 0.0), "blend_black")


def _float32_neighbors(value):
    """(largest float32 <= value, smallest float32 >= value); equal when value is a float32."""
    rounded = np.float32(value)
    if float(rounded) == value:
        return float(rounded), float(rounded)
    if float(rounded) < value:
        return float(rounded), float(np.nextafter(rounded, np.float32(np.inf)))
    return float(np.nextafter(rounded, np.float32(-np.inf))), float(rounded)


def _compare(g, value, reference, function):
    """1 where ``value (function) reference`` holds, else 0, exactly for float32 inputs.

    The double reference is replaced by its float32 neighbors so the GPU's
    single-precision comparison selects the same values the double one does.
    """
    lower, upper = _float32_neighbors(float(reference))
    exact = lower == upper

    def less(a, b):
        return float(a < b) if not _is_socket(a) else g.math("LESS_THAN", a, b)

    def greater(a, b):
        return float(a > b) if not _is_socket(a) else g.math("GREATER_THAN", a, b)

    if function == "Never":
        return 0.0
    if function == "Always":
        return 1.0
    if function == "Less":
        return less(value, upper)
    if function == "LessEqual":
        return _sub_f(g, 1.0, greater(value, lower))
    if function == "Greater":
        return greater(value, lower)
    if function == "GreaterEqual":
        return _sub_f(g, 1.0, less(value, upper))
    if function == "Equal":
        return _mul_f(g, _sub_f(g, 1.0, less(value, upper)), _sub_f(g, 1.0, greater(value, lower))) if exact else 0.0
    return _add_f(g, less(value, upper), greater(value, lower)) if exact else 1.0


def _alpha_test_closure(g, closure, alpha, function, reference):
    """Mix toward a fully transparent branch where the alpha comparison fails."""
    passed = _compare(g, alpha, reference, function)
    if not _is_socket(passed):
        return closure if float(passed) == 1.0 else _transparent_closure(g, (1.0, 1.0, 1.0))
    return _mix_closures(g, passed, _transparent_closure(g, (1.0, 1.0, 1.0)), closure)


def _set_if_exposed(owner, name, value):
    """Set an optional setting only when this Blender exposes it (an RNA property lookup, not a version switch).

    Used only where the value is cosmetic or an optional refinement, never
    for data the fidelity report depends on.
    """
    if name in owner.bl_rna.properties:
        setattr(owner, name, value)
