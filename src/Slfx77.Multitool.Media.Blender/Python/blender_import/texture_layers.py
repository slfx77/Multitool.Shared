# SPDX-License-Identifier: 0BSD
"""Texture layers for the Multitool Blender importer."""

from .contract import PackageError
from .shader_graph import (
    BLEND_INPUTS, BLEND_OPERATIONS, TEXTURE_CHANNELS, _add_f, _add_rgb, _broadcast, _clamp_f, _clamp_rgb,
    _max_f, _max_rgb, _min_f, _min_rgb, _mul_f, _mul_rgb, _sub_f, _sub_rgb,
)
from .values import _enum, _vec


# ---------------------------------------------------------------------------
# Layer algebra (SceneTextureLayer.Evaluate): swizzle, constant, equations, scale, clamp
# ---------------------------------------------------------------------------


def _swizzled(g, rgb, alpha, swizzle):
    """Apply the channel selection (four SceneTextureChannel names); identity returns the inputs."""
    names = list(swizzle or ("Red", "Green", "Blue", "Alpha"))
    if len(names) != 4:
        raise PackageError("A texture swizzle needs four channel names; found %d." % len(names))
    selectors = tuple(_enum(name, TEXTURE_CHANNELS, what="texture channel") for name in names)
    if selectors == ("Red", "Green", "Blue", "Alpha"):
        return rgb, alpha
    channels = None

    def select(selector):
        nonlocal channels
        if selector == "Zero":
            return 0.0
        if selector == "One":
            return 1.0
        if selector == "Alpha":
            return alpha
        if channels is None:
            channels = g.separate(rgb)
        return channels[("Red", "Green", "Blue").index(selector)]

    values = [select(selector) for selector in selectors]
    if selectors[:3] == ("Red", "Green", "Blue"):
        out_rgb = rgb
    else:
        out_rgb = g.combine(values[0], values[1], values[2])
    return out_rgb, values[3]


def _blend_term(term):
    """Parse a blend term into (constant4, scale4, input)."""
    constant = _vec(term.get("constant"), 4, (0.0, 0.0, 0.0, 0.0))
    scale = _vec(term.get("scale"), 4, (0.0, 0.0, 0.0, 0.0))
    selector = _enum(term.get("input"), BLEND_INPUTS, "Zero", "blend input")
    return constant, scale, selector


def _term_rgb(g, term, s_rgb, s_a, d_rgb, d_a):
    """RGB value of Constant + Scale x Input for the color channels."""
    constant, scale, selector = _blend_term(term)
    k = constant[:3]
    s = scale[:3]
    if selector == "Zero" or s == (0.0, 0.0, 0.0):
        return k
    if selector == "SourceColor":
        value = s_rgb
    elif selector == "DestinationColor":
        value = d_rgb
    elif selector == "SourceAlpha":
        value = _broadcast(g, s_a)
    elif selector == "DestinationAlpha":
        value = _broadcast(g, d_a)
    else:  # SourceAlphaSaturate: min(Sa, 1 - Da) replicated
        value = _broadcast(g, _min_f(g, s_a, _sub_f(g, 1.0, d_a)))
    return _add_rgb(g, k, _mul_rgb(g, s, value))


def _term_alpha(g, term, s_a, d_a):
    """Scalar value of Constant + Scale x Input for the alpha channel."""
    constant, scale, selector = _blend_term(term)
    k = constant[3]
    s = scale[3]
    if selector == "Zero" or s == 0.0:
        return k
    if selector in ("SourceColor", "SourceAlpha"):
        value = s_a
    elif selector in ("DestinationColor", "DestinationAlpha"):
        value = d_a
    else:  # SourceAlphaSaturate: alpha is one
        value = 1.0
    return _add_f(g, k, _mul_f(g, s, value))


def _apply_operation_rgb(g, operation, src, dst):
    if operation == "Add":
        return _add_rgb(g, src, dst)
    if operation == "Subtract":
        return _sub_rgb(g, src, dst)
    if operation == "ReverseSubtract":
        return _sub_rgb(g, dst, src)
    if operation == "Min":
        return _min_rgb(g, src, dst)
    return _max_rgb(g, src, dst)


def _apply_operation_alpha(g, operation, src, dst):
    if operation == "Add":
        return _add_f(g, src, dst)
    if operation == "Subtract":
        return _sub_f(g, src, dst)
    if operation == "ReverseSubtract":
        return _sub_f(g, dst, src)
    if operation == "Min":
        return _min_f(g, src, dst)
    return _max_f(g, src, dst)


def _equation_rgb(g, equation, s_rgb, s_a, d_rgb, d_a):
    """Evaluate a SceneBlendEquation for RGB with both colors known in the shader."""
    operation = _enum(equation.get("operation"), BLEND_OPERATIONS, "Add", "blend operation")
    source = _mul_rgb(g, s_rgb, _term_rgb(g, equation.get("sourceFactor") or {}, s_rgb, s_a, d_rgb, d_a))
    destination = _mul_rgb(g, d_rgb, _term_rgb(g, equation.get("destinationFactor") or {}, s_rgb, s_a, d_rgb, d_a))
    result = _apply_operation_rgb(g, operation, source, destination)
    if bool(equation.get("clamp", True)):
        result = _clamp_rgb(g, result)
    return result


def _equation_alpha(g, equation, s_a, d_a):
    """Evaluate a SceneBlendEquation for alpha with both values known in the shader."""
    operation = _enum(equation.get("operation"), BLEND_OPERATIONS, "Add", "blend operation")
    source = _mul_f(g, s_a, _term_alpha(g, equation.get("sourceFactor") or {}, s_a, d_a))
    destination = _mul_f(g, d_a, _term_alpha(g, equation.get("destinationFactor") or {}, s_a, d_a))
    result = _apply_operation_alpha(g, operation, source, destination)
    if bool(equation.get("clamp", True)):
        result = _clamp_f(g, result)
    return result


def _apply_layer(g, layer, sample_rgb, sample_a, acc_rgb, acc_a):
    """One layer of the shared algebra: swizzle, constant, ops, result scale, clamp."""
    s_rgb, s_a = _swizzled(g, sample_rgb, sample_a, layer.get("swizzle"))
    constant = _vec(layer.get("constant"), 4, (1.0, 1.0, 1.0, 1.0))
    s_rgb = _mul_rgb(g, s_rgb, constant[:3])
    s_a = _mul_f(g, s_a, constant[3])
    color_op = layer.get("colorOp") or _MODULATE_EQUATION
    alpha_op = layer.get("alphaOp") or _MODULATE_EQUATION
    out_rgb = _equation_rgb(g, color_op, s_rgb, s_a, acc_rgb, acc_a)
    out_a = _equation_alpha(g, alpha_op, s_a, acc_a)
    result_scale = _vec(layer.get("resultScale"), 4, (1.0, 1.0, 1.0, 1.0))
    out_rgb = _mul_rgb(g, out_rgb, result_scale[:3])
    out_a = _mul_f(g, out_a, result_scale[3])
    if bool(layer.get("clampResult", False)):
        out_rgb = _clamp_rgb(g, out_rgb)
        out_a = _clamp_f(g, out_a)
    return out_rgb, out_a


# Sample x accumulator, unclamped: the equation a portable binding implies.
_MODULATE_EQUATION = {
    "sourceFactor": {"constant": [0.0, 0.0, 0.0, 0.0], "scale": [1.0, 1.0, 1.0, 1.0],
                     "input": "DestinationColor"},
    "destinationFactor": {"constant": [0.0, 0.0, 0.0, 0.0], "scale": [0.0, 0.0, 0.0, 0.0],
                          "input": "Zero"},
    "operation": "Add",
    "clamp": False,
}
