# SPDX-License-Identifier: 0BSD
"""Material channels for the Multitool Blender importer."""

import math

from .contract import ANIMATION_LAYER_PROPERTIES
from .images import _material_layers
from .shader_graph import (
    ALPHA_MODES, BLEND_INPUTS, BLEND_OPERATIONS, LAYER_ROLES, LIGHTING_MODELS, TEXTURE_CHANNELS,
)
from .values import _enum, _optional_float, _vec


def _clearcoat_declared(entry):
    """Mirror the portable material's HasClearcoat predicate, retaining zero-factor texture declarations."""
    source = entry.get("source")
    if source is not None and (any(source.get(name) is not None for name in
                                  ("clearcoatFactor", "clearcoatRoughnessFactor", "clearcoatNormalScale"))
            or any(layer.get("role") in ("Clearcoat", "ClearcoatRoughness", "ClearcoatNormal")
                   for layer in source.get("layers") or [])):
        return True
    return (entry.get("clearcoatFactor", 0.0) != 0.0 or entry.get("clearcoatRoughnessFactor", 0.0) != 0.0
            or entry.get("clearcoatNormalScale", 1.0) != 1.0
            or any(entry.get(slot) is not None for slot in
                   ("clearcoatTexture", "clearcoatRoughnessTexture", "clearcoatNormalTexture")))


def _clearcoat_limitation(entry):
    """Refuse unimplemented compositions and malformed factors before allocating Blender material data."""
    source = entry.get("source")
    values = source if source is not None else entry
    for name, default, unit_range in (("clearcoatFactor", 0.0, True),
                                      ("clearcoatRoughnessFactor", 0.0, True),
                                      ("clearcoatNormalScale", 1.0, False)):
        value = values.get(name)
        value = default if value is None and source is not None else values.get(name, default)
        if isinstance(value, bool) or not isinstance(value, (int, float)) or not float("-inf") < value < float("inf"):
            return "Clearcoat factors must be finite numbers."
        if unit_range and not 0.0 <= value <= 1.0:
            return "Clearcoat weight and roughness must be between zero and one."
    if not _clearcoat_declared(entry):
        return None
    if source is not None:
        if not _clearcoat_declared({"source": source}):
            return "Clearcoat requires its factors and layers in the authoritative source declaration."
        for role, channels, factor in (("Clearcoat", (0,), _optional_float(source.get("clearcoatFactor"), 0.0)),
                ("ClearcoatRoughness", (1,), _optional_float(source.get("clearcoatRoughnessFactor"), 0.0)),
                ("ClearcoatNormal", (0, 1, 2), 1.0)):
            layers = [layer for layer in source.get("layers") or [] if layer.get("role") == role]
            if len(layers) > 1:
                return "Clearcoat requires at most one layer per role."
            for layer in layers:
                for channel in channels:
                    projection = _clearcoat_layer_projection(layer, channel)
                    if projection is None:
                        return "Clearcoat requires independent unclamped identity-channel layers."
                    uses_source, multiplier = projection
                    maximum = (factor if uses_source else 1.0) * multiplier
                    if (not float("-inf") < maximum < float("inf") or not 0.0 <= maximum <= 1.0
                            or role == "ClearcoatNormal" and multiplier != 1.0):
                        return "Clearcoat requires bounded factors and an unscaled RGB normal sample."
    if bool(values.get("unlit", False)) or values.get("lightingModel", "Lambert") != "MetallicRoughness":
        return "Clearcoat requires a lit metallic-roughness Principled surface."
    blend = (entry.get("renderState") or {}).get("blend")
    if ((blend is not None and bool(blend.get("enabled", True)))
            or entry.get("alphaMode") in ("Blend", "Additive", "Subtractive")):
        return "Clearcoat combined with framebuffer blending is not implemented."
    return None


def _clearcoat_layer_projection(layer, channel):
    """Reuse the existing scalar layer proof after moving exactly the consumed channel into its red slot."""
    # No authored value is mutated; the same red proof validates each required identity swizzle/equation.
    swizzle = layer.get("swizzle") or ("Red", "Green", "Blue", "Alpha")
    if len(swizzle) != 4 or swizzle[channel] != ("Red", "Green", "Blue", "Alpha")[channel]:
        return None
    def project(values, default):
        result = list(_vec(values, 4, default))
        result[0] = result[channel]
        return result
    equation = dict(layer.get("colorOp") or {})
    for key in ("sourceFactor", "destinationFactor"):
        term = dict(equation.get(key) or {})
        term["constant"] = project(term.get("constant"), (0, 0, 0, 0))
        term["scale"] = project(term.get("scale"), (0, 0, 0, 0))
        equation[key] = term
    projected = dict(layer, swizzle=("Red", "Green", "Blue", "Alpha"), colorOp=equation,
                     constant=project(layer.get("constant"), (1, 1, 1, 1)),
                     resultScale=project(layer.get("resultScale"), (1, 1, 1, 1)))
    return _transmission_layer_projection(projected)


def _source_transmission_declared(entry):
    """Preserve absent versus explicit zero and exact transmission source-layer identity."""
    source = entry.get("source")
    return source is not None and (source.get("transmissionFactor") is not None or any(
        _enum(layer.get("role"), LAYER_ROLES, what="layer role") == "Transmission"
        for layer in source.get("layers") or []))


def _ordinary_transmission_limitation(entry):
    """Reject unsupported ordinary transmission combinations without interpreting source framebuffer blending as a weight."""
    source = entry.get("source")
    declared = _source_transmission_declared(entry)
    weight = _optional_float((source if source is not None else entry).get("transmissionFactor"), 0.0)
    if not math.isfinite(weight) or not 0.0 <= weight <= 1.0:
        return "Ordinary transmission factor must be finite and between zero and one."
    if not declared and _optional_float(entry.get("transmissionFactor"), 0.0) == 0.0 and entry.get("transmissionTexture") is None:
        return None
    if source is not None and not declared:
        return "Ordinary transmission requires its factor and layers in the authoritative source material declaration."
    maximum = weight
    for layer in (source or {}).get("layers") or []:
        if _enum(layer.get("role"), LAYER_ROLES, what="layer role") != "Transmission":
            continue
        projection = _transmission_layer_projection(layer)
        if projection is None:
            return "Transmission layers require independent unclamped red-channel replacement or modulation."
        uses_source, multiplier = projection
        maximum = (maximum if uses_source else 1.0) * multiplier
        if not math.isfinite(maximum) or multiplier < 0.0 or not 0.0 <= maximum <= 1.0:
            return "Transmission layer output must remain within [0, 1] for every normalized red sample."
    if bool((source if source is not None else entry).get("unlit", False)):
        return "Ordinary transmission requires a lit Principled surface; the unlit emission-only path cannot retain it."
    if _enum((source if source is not None else entry).get("lightingModel"), LIGHTING_MODELS, "Lambert", "lighting model") != "MetallicRoughness":
        return "Ordinary transmission currently requires metallic-roughness lighting; another lighting model would change its Principled factors."
    state = entry.get("renderState") or {}
    blend = state.get("blend")
    if blend is not None and bool(blend.get("enabled", True)):
        return "Ordinary transmission cannot also apply an enabled source blend equation; their combined closure is not implemented."
    if _enum(entry.get("alphaMode"), ALPHA_MODES, "Opaque", "alpha mode") in ("Blend", "Additive", "Subtractive"):
        return ("Ordinary transmission with portable Blend/Additive/Subtractive alpha requires a combined closure that "
                "is not implemented.")
    return None


def _transmission_layer_projection(layer):
    """Mirror Core's consumed-red projection proof; arbitrary layer algebra is not admitted as a bounded weight."""
    equation = layer.get("colorOp") or {}
    swizzle = layer.get("swizzle") or ("Red", "Green", "Blue", "Alpha")
    if (bool(layer.get("clampResult", False)) or bool(equation.get("clamp", True)) or len(swizzle) != 4
            or _enum(swizzle[0], TEXTURE_CHANNELS, what="texture channel") != "Red"
            or _enum(equation.get("operation"), BLEND_OPERATIONS, "Add", "blend operation") != "Add"):
        return None

    def matches(term, constant, scale, selector):
        """Compare only the consumed channel, ignoring inactive selectors exactly as Core does."""
        term = term or {}
        return (_vec(term.get("constant"), 4, (0, 0, 0, 0))[0] == constant
                and _vec(term.get("scale"), 4, (0, 0, 0, 0))[0] == scale
                and (scale == 0 or _enum(term.get("input"), BLEND_INPUTS, "Zero", "blend input") == selector))

    source, destination = equation.get("sourceFactor"), equation.get("destinationFactor")
    replacement = matches(source, 1, 0, "Zero") and matches(destination, 0, 0, "Zero")
    modulates = (matches(source, 0, 1, "DestinationColor") and matches(destination, 0, 0, "Zero")
                 or matches(source, 0, 0, "Zero") and matches(destination, 0, 1, "SourceColor"))
    if not replacement and not modulates:
        return None
    multiplier = (_vec(layer.get("constant"), 4, (1, 1, 1, 1))[0]
                  * _vec(layer.get("resultScale"), 4, (1, 1, 1, 1))[0])
    return not replacement, multiplier


def _animation_material_default(entry, kind, layer):
    """The same authored-source-first rest factors and identity UV fallback as ScenePropertyPoseState."""
    source = entry.get("source") or {}
    if kind in ANIMATION_LAYER_PROPERTIES:
        transform = ((_material_layers(entry)[layer].get("binding") or {}).get("transform") or {})
        if kind == "LayerRotation":
            return (_optional_float(transform.get("rotation"), 0.0),)
        member, fallback = ("offset", (0, 0)) if kind.startswith("LayerOffset") else ("scale", (1, 1))
        return (_vec(transform.get(member), 2, fallback)[0 if kind.endswith("U") else 1],)
    if kind in ("MaterialBaseColor", "MaterialAlpha"):
        value = source.get("baseColor")
        values = _vec(entry.get("baseColor") if value is None else value, 4, (1, 1, 1, 1))
        return values[:3] if kind == "MaterialBaseColor" else (values[3],)
    if kind == "MaterialEmissiveStrength":
        value = source.get("emissiveMultiplier")
        return (_optional_float(entry.get("emissiveStrength") if value is None else value, 1.0),)
    source_member, portable_member, fallback = {
        "MaterialSpecularColor": ("specularColor", "specularColorFactor", (1, 1, 1)),
        "MaterialEmissiveColor": ("emissiveColor", "emissiveFactor", (0, 0, 0))}[kind]
    value = source.get(source_member)
    return _vec(entry.get(portable_member) if value is None else value, 3, fallback)
