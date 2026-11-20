# SPDX-License-Identifier: 0BSD
"""Surface for the Multitool Blender importer."""

import math

from .contract import PackageError, UV_LAYER_LIMIT, VERTEX_COLOR_LAYER
from .images import COLOR_ROLES, _image_alpha_mode, _material_layers
from .material_channels import _animation_material_default, _clearcoat_layer_projection
from .sampler_groups import (
    _apply_group, _binding_uv_set, _sample_binding, _srgb_curve_group, _srgb_decode_value,
    _srgb_encode_value,
)
from .shader_graph import (
    LAYER_ROLES, LIGHTING_MODELS, NORMAL_GREENS, ROLE_CHAIN, VERTEX_COLOR_SOURCES, VERTEX_LIGHTING_MODES,
    _add_f, _add_rgb, _as_components, _broadcast, _clamp_f, _component, _is_socket, _mul_f, _mul_rgb,
    _scale_rgb, _sub_f, _sub_rgb,
)
from .texture_layers import _apply_layer
from .values import _enum, _optional_float, _optional_int, _set_prop, _vec


# ---------------------------------------------------------------------------
# Surface values: layers, portable slots, vertex color, occlusion, view angle
# ---------------------------------------------------------------------------


class _Surface:
    """Per-material shading values (node sockets or constants) in Blender's linear space."""

    __slots__ = ("base_rgb", "alpha", "emission", "normal", "roughness", "metallic",
                 "specular_level", "specular_tint", "ior", "lit", "transmission_weight",
                 "has_clearcoat", "coat_weight", "coat_roughness", "coat_normal")

    def __init__(self):
        self.base_rgb = (1.0, 1.0, 1.0)
        self.alpha = 1.0
        self.emission = (0.0, 0.0, 0.0)
        self.normal = None
        self.roughness = 1.0
        self.metallic = 0.0
        self.specular_level = 0.5
        self.specular_tint = (1.0, 1.0, 1.0)
        self.ior = 1.5
        self.lit = True
        self.transmission_weight = 0.0
        self.has_clearcoat = False
        self.coat_weight = 0.0
        self.coat_roughness = 0.0
        self.coat_normal = None


def _srgb(g, rgb, encode):
    """Encode (linear to sRGB) or decode an RGB value; constants fold in Python."""
    if not _is_socket(rgb):
        function = _srgb_encode_value if encode else _srgb_decode_value
        return tuple(function(component) for component in _as_components(rgb, 3))
    return _apply_group(g, _srgb_curve_group(encode), rgb)


def _sample(g, ctx, binding, want_color, layer_index=None, portable_base=False):
    """Sample a binding in the domain its role reads; None when the image is missing.

    Color roles read linear values, data roles the stored values. An image
    whose Blender color space differs from the role (a ``Mixed`` image, or
    an unbound-by-role declaration) is converted here with the sRGB groups.
    """
    image_index = _optional_int(binding.get("image"), -1)
    entries = ctx.manifest.get("images") or []
    if not 0 <= image_index < len(entries):
        raise PackageError("A texture binding names the absent image %d." % image_index)
    alpha_mode = _image_alpha_mode(entries[image_index], getattr(g, "material_entry", None),
                                   portable_base=portable_base and want_color)
    sampled = _sample_binding(g, ctx, binding, layer_index, alpha_mode)
    if sampled is None:
        return None
    rgb, alpha, _entry = sampled
    space = ctx.images[int(binding.get("image"))].colorspace_settings.name
    if want_color and space == "Non-Color":
        rgb = _srgb(g, rgb, False)
    elif not want_color and space != "Non-Color":
        rgb = _srgb(g, rgb, True)
    return rgb, alpha


def _run_chain(g, ctx, layers, chain, rgb, alpha):
    """Apply every layer of one role chain in source order; returns (rgb, alpha, layers applied)."""
    applied = 0
    for layer_index, layer in enumerate(layers):
        role = _enum(layer.get("role"), LAYER_ROLES, what="layer role")
        if ROLE_CHAIN.get(role) != chain:
            continue
        # Explicit layer equations consume stored channels, even on the base chain.
        sampled = _sample(g, ctx, layer.get("binding") or {}, role in COLOR_ROLES, layer_index)
        if sampled is None:
            continue
        rgb, alpha = _apply_layer(g, layer, sampled[0], sampled[1], rgb, alpha)
        applied += 1
    return rgb, alpha, applied


def _first_chain_uv_set(layers, chain):
    """The UV set of the first layer feeding a chain (the normal map's tangent space)."""
    for layer in layers:
        if ROLE_CHAIN.get(_enum(layer.get("role"), LAYER_ROLES, what="layer role")) == chain:
            return _binding_uv_set(layer.get("binding") or {})
    return 0


def _unwired_layer_nodes(g, ctx, layers):
    """Parallax, Environment and EnvironmentMask layers: the image is packed and shown, not wired."""
    for index, layer in enumerate(layers):
        role = _enum(layer.get("role"), LAYER_ROLES, what="layer role")
        if role in ROLE_CHAIN:
            continue
        image_index = _optional_int((layer.get("binding") or {}).get("image"), -1)
        if not 0 <= image_index < len(ctx.images):
            raise PackageError("Layer %d names the absent image %d." % (index, image_index))
        if ctx.images[image_index] is None:
            ctx.missing.append(image_index)
            continue
        node = g.node("ShaderNodeTexImage", "unwired_%s" % role)
        node.image = ctx.images[image_index]
        _set_prop(node, "mt_source_binding", layer.get("binding"))
        _set_prop(node, "mt_layer_index", index)
        _set_prop(node, "mt_role", role)


def _rgba(value, default):
    """(rgb tuple, alpha float) from a manifest RGBA list."""
    components = _vec(value, 4, default)
    return components[:3], components[3]


def _material_property(g, kind, original):
    """Bind source factors before layer/texture algebra, keeping static graphs unchanged.

    Value outputs are unbounded scalar RNA properties. Separate RGB scalars avoid
    color socket clamping and retain HDR/negative source factors verbatim.
    """
    if (kind, -1) not in g.animation_properties:
        return original
    defaults = _animation_material_default(g.material_entry, kind, -1)
    sockets, bindings = [], []
    for component, value in enumerate(defaults):
        node = g.node("ShaderNodeValue", "source_%s_%d" % (kind, component))
        socket = node.outputs[0]
        socket.default_value = value
        _set_prop(node, "mt_material_index", g.material_index)
        _set_prop(node, "mt_property_kind", kind)
        _set_prop(node, "mt_property_component", component)
        sockets.append(socket)
        bindings.append((socket.path_from_id("default_value"), 0, value))
    g.property_bindings[kind, -1] = bindings
    return g.combine(*sockets) if len(sockets) == 3 else sockets[0]


def _signed_normal_rule(ctx, binding):
    """Identify the admitted signed numeric projection; unrelated bindings retain their original sample domain."""
    if ctx is None:
        return None
    entries = ctx.manifest.get("images") or []
    index = _optional_int((binding or {}).get("image"), -1)
    if not 0 <= index < len(entries):
        raise PackageError("A normal binding names an absent image.")
    image = entries[index]
    descriptor = image.get("descriptor") or {}
    selected = image.get("payloadDescriptor") or {}
    identity = (descriptor.get("pixelFormatNamespace"), descriptor.get("pixelFormatCode"))
    if (image.get("packing") != "Derivation" or identity not in (("DXGI", "84"), ("FourCC", "BC5S"))
            or selected.get("pixelFormatNamespace") != "OpenEXR" or selected.get("pixelFormatCode") != "FLOAT"):
        return None
    transforms = image.get("displayTransforms") or []
    if (len(transforms) != 1 or transforms[0].get("type") != "SceneNormalZReconstruction"
            or transforms[0].get("inputSigned") is not True or type(transforms[0].get("positiveZ")) is not bool):
        raise PackageError("Signed BC5 normals require their explicit signed NormalZ declaration.")
    return transforms[0]


def _signed_normal_color(g, ctx, binding, sampled):
    """Reconstruct Z after filtering signed XY, then encode for Blender's ordinary tangent normal node."""
    rule = _signed_normal_rule(ctx, binding)
    if rule is None:
        return sampled
    x, y, _ = g.separate(sampled)
    length2 = _add_f(g, _mul_f(g, x, x), _mul_f(g, y, y))
    z = g.math("SQRT", g.math("MAXIMUM", _sub_f(g, 1.0, length2), 0.0))
    if not rule["positiveZ"]:
        z = _mul_f(g, z, -1.0)
    return g.combine(_mul_f(g, _add_f(g, x, 1.0), 0.5),
                     _mul_f(g, _add_f(g, y, 1.0), 0.5),
                     _mul_f(g, _add_f(g, z, 1.0), 0.5))


def _signed_normal_chain_color(g, ctx, layers, chain, sampled):
    """Only a single identity normal occurrence can preserve this signed image's declared interpretation."""
    if ctx is None:
        return sampled
    occurrences = [layer for layer in layers if ROLE_CHAIN.get(_enum(layer.get("role"), LAYER_ROLES,
                  what="layer role")) == chain]
    signed = [layer for layer in occurrences if _signed_normal_rule(ctx, layer.get("binding")) is not None]
    if not signed:
        return sampled
    layer = signed[0]
    if (len(occurrences) != 1 or layer.get("coordinateGenerator") is not None or layer.get("vertexFactor") is not None
            or layer.get("clampSample", False) or any(
                (projection := _clearcoat_layer_projection(layer, channel)) is None or projection[1] != 1.0
                for channel in range(3))):
        raise PackageError("Signed BC5 normals require one unscaled identity-channel normal layer.")
    return _signed_normal_color(g, ctx, layer.get("binding"), sampled)


def _layered_surface(g, ctx, entry, source, surface):
    """Fill the surface from the ordered source layers with Shared's per-role accumulators."""
    layers = _material_layers(entry)
    surface.base_rgb, surface.alpha = _rgba(source.get("baseColor"), (1.0, 1.0, 1.0, 1.0))
    surface.base_rgb = _material_property(g, "MaterialBaseColor", surface.base_rgb)
    surface.alpha = _material_property(g, "MaterialAlpha", surface.alpha)
    surface.base_rgb, surface.alpha, _ = _run_chain(g, ctx, layers, "base", surface.base_rgb, surface.alpha)

    emissive = _vec(source.get("emissiveColor"), 3, (0.0, 0.0, 0.0))
    emissive = _material_property(g, "MaterialEmissiveColor", emissive)
    glow, _, _ = _run_chain(g, ctx, layers, "glow", emissive, 1.0)
    multiplier = _material_property(g, "MaterialEmissiveStrength", _optional_float(source.get("emissiveMultiplier"), 1.0))
    surface.emission = _mul_rgb(g, glow, _broadcast(g, multiplier))

    normal, _, normal_layers = _run_chain(g, ctx, layers, "normal", (1.0, 1.0, 1.0), 1.0)
    if normal_layers:
        normal = _signed_normal_chain_color(g, ctx, layers, "normal", normal)
        green = ((source.get("normalGreen") or {}).get("green"))
        scale = _optional_float(source.get("normalScale"), _optional_float(entry.get("normalScale"), 1.0))
        surface.normal = _normal_map(g, normal, _first_chain_uv_set(layers, "normal"),
                                     _enum(green, NORMAL_GREENS, "Up", "normal green") == "Down", scale)

    strength = _optional_float(source.get("specularFactor"), 1.0)
    _, specular, _ = _run_chain(g, ctx, layers, "specular", (strength, strength, strength), strength)
    surface.specular_level = _mul_f(g, specular, 0.5)
    tint = _vec(source.get("specularColor"), 3, (1.0, 1.0, 1.0))
    tint = _material_property(g, "MaterialSpecularColor", tint)
    surface.specular_tint, _, _ = _run_chain(g, ctx, layers, "specularColor", tint, 1.0)

    roughness = _optional_float(source.get("roughnessFactor"), 1.0)
    metallic = _optional_float(source.get("metallicFactor"), 0.0)
    packed, _, _ = _run_chain(g, ctx, layers, "metallicRoughness", (1.0, roughness, metallic), 1.0)
    surface.roughness = _component(g, packed, 1)
    surface.metallic = _component(g, packed, 2)

    occlusion, _, occlusion_layers = _run_chain(g, ctx, layers, "occlusion", (1.0, 1.0, 1.0), 1.0)
    if occlusion_layers:
        _apply_occlusion(g, surface, _component(g, occlusion, 0),
                         _optional_float(source.get("occlusionStrength"), 1.0))
    surface.ior = _optional_float(source.get("indexOfRefraction"),
                                  _optional_float(entry.get("indexOfRefraction"), 1.5))
    weight = _optional_float(source.get("transmissionFactor"), 0.0)
    transmitted, _, _ = _run_chain(g, ctx, layers, "transmission", (weight, weight, weight), 1.0)
    surface.transmission_weight = _component(g, transmitted, 0)
    _unwired_layer_nodes(g, ctx, layers)


def _portable_surface(g, ctx, entry, surface):
    """Fill the surface from the portable slots (a material with no source declaration)."""
    surface.base_rgb, surface.alpha = _rgba(entry.get("baseColor"), (1.0, 1.0, 1.0, 1.0))
    surface.base_rgb = _material_property(g, "MaterialBaseColor", surface.base_rgb)
    surface.alpha = _material_property(g, "MaterialAlpha", surface.alpha)
    sampled = _sample(g, ctx, entry["texture"], True, portable_base=True) if entry.get("texture") else None
    if sampled is not None:
        surface.base_rgb = _mul_rgb(g, surface.base_rgb, sampled[0])
        surface.alpha = _mul_f(g, surface.alpha, sampled[1])

    emission = _vec(entry.get("emissiveFactor"), 3, (0.0, 0.0, 0.0))
    emission = _material_property(g, "MaterialEmissiveColor", emission)
    multiplier = _material_property(g, "MaterialEmissiveStrength", _optional_float(entry.get("emissiveStrength"), 1.0))
    surface.emission = _mul_rgb(g, emission, _broadcast(g, multiplier))
    sampled = _sample(g, ctx, entry["emissiveTexture"], True) if entry.get("emissiveTexture") else None
    if sampled is not None:
        surface.emission = _mul_rgb(g, surface.emission, sampled[0])

    sampled = _sample(g, ctx, entry["normalTexture"], False) if entry.get("normalTexture") else None
    if sampled is not None:
        normal = _signed_normal_color(g, ctx, entry["normalTexture"], sampled[0])
        surface.normal = _normal_map(g, normal, _binding_uv_set(entry["normalTexture"]), False,
                                     _optional_float(entry.get("normalScale"), 1.0))

    surface.roughness = _optional_float(entry.get("roughnessFactor"), 1.0)
    surface.metallic = _optional_float(entry.get("metallicFactor"), 0.0)
    sampled = (_sample(g, ctx, entry["metallicRoughnessTexture"], False)
               if entry.get("metallicRoughnessTexture") else None)
    if sampled is not None:
        _, green, blue = g.separate(sampled[0])
        surface.roughness = _mul_f(g, green, surface.roughness)
        surface.metallic = _mul_f(g, blue, surface.metallic)

    strength = _optional_float(entry.get("specularFactor"), 1.0)
    sampled = _sample(g, ctx, entry["specularTexture"], False) if entry.get("specularTexture") else None
    if sampled is not None:
        strength = _mul_f(g, sampled[1], strength)
    surface.specular_level = _mul_f(g, strength, 0.5)
    surface.specular_tint = _vec(entry.get("specularColorFactor"), 3, (1.0, 1.0, 1.0))
    surface.specular_tint = _material_property(g, "MaterialSpecularColor", surface.specular_tint)
    sampled = _sample(g, ctx, entry["specularColorTexture"], True) if entry.get("specularColorTexture") else None
    if sampled is not None:
        surface.specular_tint = _mul_rgb(g, surface.specular_tint, sampled[0])

    sampled = _sample(g, ctx, entry["occlusionTexture"], False) if entry.get("occlusionTexture") else None
    if sampled is not None:
        _apply_occlusion(g, surface, _component(g, sampled[0], 0),
                         _optional_float(entry.get("occlusionStrength"), 1.0))
    surface.ior = _optional_float(entry.get("indexOfRefraction"), 1.5)
    surface.transmission_weight = _optional_float(entry.get("transmissionFactor"), 0.0)
    sampled = _sample(g, ctx, entry["transmissionTexture"], False) if entry.get("transmissionTexture") else None
    if sampled is not None:
        surface.transmission_weight = _mul_f(g, surface.transmission_weight, _component(g, sampled[0], 0))


def _clearcoat_surface(g, ctx, entry, surface):
    """Convert independent linear R/G coat factors and its own normal to Principled inputs; no renderer parity claim."""
    surface.has_clearcoat = True
    source = entry.get("source")
    if source is not None:
        layers = _material_layers(entry)
        weight = _optional_float(source.get("clearcoatFactor"), 0.0)
        roughness = _optional_float(source.get("clearcoatRoughnessFactor"), 0.0)
        coat, _, _ = _run_chain(g, ctx, layers, "clearcoat", (weight, weight, weight), 1.0)
        rough, _, _ = _run_chain(g, ctx, layers, "clearcoatRoughness", (roughness, roughness, roughness), 1.0)
        surface.coat_weight, surface.coat_roughness = _component(g, coat, 0), _component(g, rough, 1)
        normal, _, occurrences = _run_chain(g, ctx, layers, "clearcoatNormal", (1.0, 1.0, 1.0), 1.0)
        if occurrences:
            normal = _signed_normal_chain_color(g, ctx, layers, "clearcoatNormal", normal)
            surface.coat_normal = _normal_map(g, normal, _first_chain_uv_set(layers, "clearcoatNormal"), False,
                                             _optional_float(source.get("clearcoatNormalScale"), 1.0))
        return
    surface.coat_weight = _optional_float(entry.get("clearcoatFactor"), 0.0)
    surface.coat_roughness = _optional_float(entry.get("clearcoatRoughnessFactor"), 0.0)
    sampled = _sample(g, ctx, entry["clearcoatTexture"], False) if entry.get("clearcoatTexture") else None
    if sampled is not None:
        surface.coat_weight = _mul_f(g, surface.coat_weight, _component(g, sampled[0], 0))
    sampled = (_sample(g, ctx, entry["clearcoatRoughnessTexture"], False)
               if entry.get("clearcoatRoughnessTexture") else None)
    if sampled is not None:
        surface.coat_roughness = _mul_f(g, surface.coat_roughness, _component(g, sampled[0], 1))
    binding = entry.get("clearcoatNormalTexture")
    sampled = _sample(g, ctx, binding, False) if binding else None
    if sampled is not None:
        normal = _signed_normal_color(g, ctx, binding, sampled[0])
        surface.coat_normal = _normal_map(g, normal, _binding_uv_set(binding), False,
                                         _optional_float(entry.get("clearcoatNormalScale"), 1.0))
    # Unlinked Coat Normal uses the surface normal, never the base's independently perturbed normal.


def _apply_occlusion(g, surface, occlusion, strength):
    """Ambient-occlusion multiply: base *= 1 + strength * (occlusion - 1)."""
    factor = _add_f(g, 1.0 - strength, _mul_f(g, occlusion, strength))
    surface.base_rgb = _mul_rgb(g, surface.base_rgb, _broadcast(g, factor))


def _normal_map(g, color, set_index, green_down, scale):
    """A tangent-space Normal Map node; the green convention and normal scale are handled in nodes."""
    if green_down:
        red, green, blue = g.separate(color)
        color = g.combine(red, _sub_f(g, 1.0, green), blue)
    if scale != 1.0:
        centered = _sub_rgb(g, _scale_rgb(g, color, 2.0), (1.0, 1.0, 1.0))
        scaled = _mul_rgb(g, centered, (scale, scale, 1.0))
        color = _scale_rgb(g, _add_rgb(g, scaled, (1.0, 1.0, 1.0)), 0.5)
    node = g.node("ShaderNodeNormalMap", "normal_map")
    node.space = "TANGENT"
    if set_index < UV_LAYER_LIMIT:
        node.uv_map = "uv%d" % set_index
    node.inputs["Strength"].default_value = 1.0
    g.plug(color, node.inputs["Color"])
    return node.outputs["Normal"]


def _apply_lighting_model(source, entry, surface):
    """Principled inputs per lighting model (the document-level lighting row)."""
    declared = (source or {}).get("lightingModel", entry.get("lightingModel"))
    model = _enum(declared, LIGHTING_MODELS, "Lambert", "lighting model")
    if model == "Lambert":
        surface.roughness = 1.0
        surface.metallic = 0.0
        surface.specular_level = 0.0
    elif model in ("Phong", "BlinnPhong"):
        glossiness = (source or {}).get("glossiness")
        if glossiness is not None and float(glossiness) > -2.0:
            surface.roughness = math.sqrt(2.0 / (float(glossiness) + 2.0))
    return model


def _vertex_color_use(state):
    """(source, neutral scale RGBA, alpha affects opacity); undeclared state multiplies base color."""
    use = state.get("vertexColorUse")
    if use is None:
        return "AmbientDiffuse", (1.0, 1.0, 1.0, 1.0), True
    # The lighting mode is validated and kept in mt_render_state; lit versus
    # unlit shading follows the material's own unlit declaration.
    _enum(use.get("lighting"), VERTEX_LIGHTING_MODES, what="vertex lighting mode")
    return (_enum(use.get("source"), VERTEX_COLOR_SOURCES, what="vertex color source"),
            _vec(use.get("neutralScale"), 4, (1.0, 1.0, 1.0, 1.0)),
            bool(use.get("useAlphaForOpacity", True)))


def _apply_vertex_color(g, surface, state, key):
    """Route the Color attribute into base color or emission per the declared source (D:578, D:621)."""
    source, neutral, use_alpha = _vertex_color_use(state)
    if source == "Ignore" and not use_alpha:
        return
    node = g.node("ShaderNodeVertexColor", "vertex_color")
    node.layer_name = VERTEX_COLOR_LAYER
    domain, storage = key
    raw = node.outputs["Color"]
    if storage == "byte":
        raw = _srgb(g, raw, True)
    raw = _mul_rgb(g, raw, neutral[:3])
    if source == "AmbientDiffuse":
        if domain == "gamma":
            surface.base_rgb = _srgb(g, _mul_rgb(g, _srgb(g, surface.base_rgb, True), raw), False)
        else:
            surface.base_rgb = _mul_rgb(g, surface.base_rgb, raw)
    elif source == "Emissive":
        surface.emission = _add_rgb(g, surface.emission, _srgb(g, raw, False) if domain == "gamma" else raw)
    if use_alpha:
        surface.alpha = _mul_f(g, surface.alpha, _mul_f(g, node.outputs["Alpha"], neutral[3]))


def _view_angle_factor(g, ramp):
    """The clamped linear opacity ramp over the normal/view dot product (SceneViewAngleOpacity)."""
    if ramp is None or not bool(ramp.get("enabled", True)):
        return 1.0
    start = float(ramp.get("startCosine"))
    stop = float(ramp.get("stopCosine"))
    start_opacity = float(ramp.get("startOpacity"))
    stop_opacity = float(ramp.get("stopOpacity"))
    span = stop - start
    if span == 0.0 or abs(span) < float(ramp.get("degenerateSpanTolerance") or 0.0):
        weight = float(ramp.get("degenerateWeight", 0.5))
    else:
        if bool(ramp.get("absoluteDot", True)):
            layer = g.node("ShaderNodeLayerWeight", "view_angle")
            layer.inputs["Blend"].default_value = 0.5
            dot = _sub_f(g, 1.0, layer.outputs["Facing"])
        else:
            geometry = g.node("ShaderNodeNewGeometry", "view_angle")
            product = g.node("ShaderNodeVectorMath", "view_dot")
            product.operation = "DOT_PRODUCT"
            g.link(geometry.outputs["Normal"], product.inputs[0])
            g.link(geometry.outputs["Incoming"], product.inputs[1])
            # Blender flips the shading normal toward the viewer; undo it on back faces.
            sign = _sub_f(g, 1.0, _mul_f(g, geometry.outputs["Backfacing"], 2.0))
            dot = _mul_f(g, product.outputs["Value"], sign)
        weight = _clamp_f(g, g.math("DIVIDE", _sub_f(g, dot, start), span))
    return _add_f(g, start_opacity, _mul_f(g, weight, stop_opacity - start_opacity))
