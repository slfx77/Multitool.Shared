# SPDX-License-Identifier: 0BSD
"""Sampler groups for the Multitool Blender importer."""

import math
import bpy

from .contract import ANIMATION_LAYER_PROPERTIES, PackageError, UV_LAYER_LIMIT, V_FLIP_CONTAINERS
from .images import _image_variant
from .shader_graph import (
    BLENDER_EXTENSION, TEXTURE_FILTERS, WRAP_MODES, _Graph, _add_f, _as_components, _enabled_socket,
    _is_socket, _mul_f,
)
from .values import _enum, _optional_float, _optional_int, _set_prop, _vec


# ---------------------------------------------------------------------------
# Shared node groups: sRGB curves and the per-axis wrap sampler
# ---------------------------------------------------------------------------


def _channel_function_group(name, build_channel):
    """Create (once) a group applying one scalar function to each RGB channel."""
    group = bpy.data.node_groups.get(name)
    if group is not None:
        return group
    group = bpy.data.node_groups.new(name, "ShaderNodeTree")
    group.interface.new_socket(name="Color", in_out="INPUT", socket_type="NodeSocketColor")
    group.interface.new_socket(name="Color", in_out="OUTPUT", socket_type="NodeSocketColor")
    g = _Graph(group, name)
    inputs = g.node("NodeGroupInput", "input")
    outputs = g.node("NodeGroupOutput", "output")
    channels = g.separate(inputs.outputs["Color"])
    results = [build_channel(g, channel) for channel in channels]
    g.link(g.combine(results[0], results[1], results[2]), outputs.inputs["Color"])
    return group


def _srgb_encode_channel(g, x):
    """Linear to sRGB-encoded: x <= 0.0031308 ? 12.92 x : 1.055 x^(1/2.4) - 0.055."""
    positive = g.math("MAXIMUM", x, 0.0)
    linear_part = g.math("MULTIPLY", positive, 12.92)
    powered = g.math("POWER", positive, 1.0 / 2.4)
    curve_part = g.math("SUBTRACT", g.math("MULTIPLY", powered, 1.055), 0.055)
    mask = g.math("LESS_THAN", positive, 0.0031308)
    return _add_f(g, _mul_f(g, mask, linear_part),
                  _mul_f(g, g.math("SUBTRACT", 1.0, mask), curve_part))


def _srgb_decode_channel(g, x):
    """sRGB-encoded to linear: x <= 0.04045 ? x / 12.92 : ((x + 0.055) / 1.055)^2.4."""
    positive = g.math("MAXIMUM", x, 0.0)
    linear_part = g.math("DIVIDE", positive, 12.92)
    curve_part = g.math("POWER", g.math("DIVIDE", g.math("ADD", positive, 0.055), 1.055), 2.4)
    mask = g.math("LESS_THAN", positive, 0.04045)
    return _add_f(g, _mul_f(g, mask, linear_part),
                  _mul_f(g, g.math("SUBTRACT", 1.0, mask), curve_part))


def _srgb_curve_group(encode):
    """The shared sRGB encode or decode node group (design D:622)."""
    if encode:
        return _channel_function_group("mt_srgb_encode", _srgb_encode_channel)
    return _channel_function_group("mt_srgb_decode", _srgb_decode_channel)


def _apply_group(g, group, rgb):
    """Run an RGB value through a Color -> Color node group."""
    node = g.node("ShaderNodeGroup", group.name)
    node.node_tree = group
    g.plug(rgb, node.inputs["Color"])
    return node.outputs["Color"]


def _new_rgba_mix(tree, factor, color_a, color_b, prefix):
    """RGBA Mix node with socket or constant operands (moved from NMT, both operands may be sockets)."""
    node = tree.nodes.new("ShaderNodeMix")
    node.data_type = "RGBA"
    node.name = node.label = prefix
    factor_input = _enabled_socket(node.inputs, "Factor")
    a_input = _enabled_socket(node.inputs, "A")
    b_input = _enabled_socket(node.inputs, "B")
    result = _enabled_socket(node.outputs, "Result")
    if factor_input is None or a_input is None or b_input is None or result is None:
        raise RuntimeError("Blender RGBA Mix sockets are unavailable")
    for value, target in ((factor, factor_input), (color_a, a_input), (color_b, b_input)):
        if _is_socket(value):
            tree.links.new(value, target)
        elif target.type == "VALUE":
            target.default_value = float(value)
        else:
            target.default_value = _as_components(value, 4)
    return result


def _wrap_sampler_group(image, wrap_u, wrap_v, nearest):
    """Portable sampling with independent axes; mixed linear uses base-level taps.

    Moved from NMT (_new_standard_unlit_image_node). Folding UVs before a single
    linear lookup loses repeat seam taps. Address each integer texel instead,
    then interpolate the decoded RGB and alpha. Native LOD, quantized filtering
    and authored mip selection are separate.
    """
    name = "mt_sampler %s %s/%s %s" % (image.name, wrap_u, wrap_v, "nearest" if nearest else "bilinear")
    existing = bpy.data.node_groups.get(name)
    if existing is not None:
        return existing
    width, height = image.size
    if width < 1 or height < 1:
        raise PackageError("Image '%s' has no pixels to sample." % image.name)
    group = bpy.data.node_groups.new(name, "ShaderNodeTree")
    group.interface.new_socket(name="Vector", in_out="INPUT", socket_type="NodeSocketVector")
    group.interface.new_socket(name="Color", in_out="OUTPUT", socket_type="NodeSocketColor")
    group.interface.new_socket(name="Alpha", in_out="OUTPUT", socket_type="NodeSocketFloat")

    def node(kind, label):
        result = group.nodes.new(kind)
        result.name = result.label = "mt_sampler_" + label
        return result

    def math_node(operation, label, *values):
        result = node("ShaderNodeMath", label)
        result.operation = operation
        for index, value in enumerate(values):
            if isinstance(value, (int, float)):
                result.inputs[index].default_value = value
            else:
                group.links.new(value, result.inputs[index])
        return result.outputs[0]

    inputs = node("NodeGroupInput", "INPUT")
    split = node("ShaderNodeSeparateXYZ", "UV")
    group.links.new(inputs.outputs["Vector"], split.inputs["Vector"])

    def axis(component, size, wrap):
        scaled = math_node("MULTIPLY", component + "_SCALED", split.outputs[component], size)
        texel = scaled if nearest else math_node("SUBTRACT", component + "_TEXEL", scaled, 0.5)
        lower = math_node("FLOOR", component + "_LOWER", texel)
        fraction = math_node("SUBTRACT", component + "_FRACTION", texel, lower)
        taps = (lower,) if nearest else (lower, math_node("ADD", component + "_UPPER", lower, 1.0))
        centers = []
        for index, tap in enumerate(taps):
            label = component + "_" + str(index)
            if wrap == "ClampToEdge":
                positive = math_node("MAXIMUM", label + "_POSITIVE", tap, 0.0)
                addressed = math_node("MINIMUM", label + "_CLAMPED", positive, size - 1)
            else:
                period_size = size * (2 if wrap == "MirroredRepeat" else 1)
                quotient = math_node("DIVIDE", label + "_QUOTIENT", tap, period_size)
                period = math_node("FLOOR", label + "_PERIOD", quotient)
                cycles = math_node("MULTIPLY", label + "_CYCLES", period, period_size)
                addressed = math_node("SUBTRACT", label + "_WRAPPED", tap, cycles)
                if wrap == "MirroredRepeat":
                    reflected = math_node("SUBTRACT", label + "_REFLECTED", 2 * size - 1, addressed)
                    addressed = math_node("MINIMUM", label + "_MIRRORED", addressed, reflected)
            center = math_node("ADD", label + "_CENTER", addressed, 0.5)
            centers.append(math_node("DIVIDE", label + "_UV", center, size))
        return centers, fraction

    u, fu = axis("X", width, wrap_u)
    v, fv = axis("Y", height, wrap_v)
    samples = {}
    for y, v_coord in enumerate(v):
        for x, u_coord in enumerate(u):
            suffix = str(x) + str(y)
            coord = node("ShaderNodeCombineXYZ", "TAP_UV_" + suffix)
            group.links.new(u_coord, coord.inputs["X"])
            group.links.new(v_coord, coord.inputs["Y"])
            tap = node("ShaderNodeTexImage", "TEXTURE_" + suffix)
            tap.image = image
            tap.interpolation = "Closest"
            tap.extension = "EXTEND"
            group.links.new(coord.outputs["Vector"], tap.inputs["Vector"])
            samples[x, y] = (tap.outputs["Color"], tap.outputs["Alpha"])

    def mix(label, factor, low, high):
        color = _new_rgba_mix(group, factor, low[0], high[0], "mt_sampler_" + label + "_COLOR")
        delta = math_node("SUBTRACT", label + "_ALPHA_DELTA", high[1], low[1])
        weighted = math_node("MULTIPLY", label + "_ALPHA_WEIGHT", delta, factor)
        alpha = math_node("ADD", label + "_ALPHA", low[1], weighted)
        return color, alpha

    color, alpha = samples[0, 0] if nearest else mix(
        "BILINEAR", fv, mix("ROW_0", fu, samples[0, 0], samples[1, 0]),
        mix("ROW_1", fu, samples[0, 1], samples[1, 1]))
    output = node("NodeGroupOutput", "OUTPUT")
    group.links.new(color, output.inputs["Color"])
    group.links.new(alpha, output.inputs["Alpha"])
    return group


# ---------------------------------------------------------------------------
# Texture sampling: UV routing and image nodes
# ---------------------------------------------------------------------------


def _flip_v(g, uv):
    """Mapping node computing (u, 1 - v): the Blender/source UV origin flip."""
    node = g.node("ShaderNodeMapping", "flip_v")
    node.vector_type = "POINT"
    g.link(uv, node.inputs["Vector"])
    node.inputs["Location"].default_value = (0.0, 1.0, 0.0)
    node.inputs["Rotation"].default_value = (0.0, 0.0, 0.0)
    node.inputs["Scale"].default_value = (1.0, -1.0, 1.0)
    return node.outputs["Vector"]


def _binding_uv_set(binding):
    """The coordinate set a binding samples: the effective set (after any override)."""
    effective = binding.get("effectiveTextureCoordinateSet")
    if effective is not None:
        return int(effective)
    transform = binding.get("transform") or {}
    if transform.get("textureCoordinateOverride") is not None:
        return int(transform["textureCoordinateOverride"])
    return _optional_int(binding.get("textureCoordinateSet"), 0)


def _uv_map_socket(g, set_index):
    """The corner UV vector of set ``uv{k}``: a UV Map node, or an Attribute node past the layer limit."""
    name = "uv%d" % set_index
    if set_index < UV_LAYER_LIMIT:
        node = g.node("ShaderNodeUVMap", name)
        node.uv_map = name
        return node.outputs["UV"]
    node = g.node("ShaderNodeAttribute", name)
    node.attribute_type = "GEOMETRY"
    node.attribute_name = name
    return node.outputs["Vector"]


def _uv_socket(g, binding, container, layer_index=None):
    """The UV vector for a binding: its UV map, optional transform and image-class flip."""
    transform = binding.get("transform")
    animated = layer_index is not None and any((kind, layer_index) in g.animation_properties
                                               for kind in ANIMATION_LAYER_PROPERTIES)
    if animated and transform is None:
        transform = {}
    uv = _uv_map_socket(g, _binding_uv_set(binding))
    flip_image = container.lower() in V_FLIP_CONTAINERS
    if transform is None and not flip_image:
        return uv
    # Transforms are authored in source UV space (V down); the mesh stores
    # Blender-space UVs, so flip into source space, transform, flip back.
    uv = _flip_v(g, uv)
    if transform is not None:
        offset = _vec(transform.get("offset"), 2, (0.0, 0.0))
        scale = _vec(transform.get("scale"), 2, (1.0, 1.0))
        rotation = _optional_float(transform.get("rotation"), 0.0)
        node = g.node("ShaderNodeMapping", "uv_transform")
        node.vector_type = "POINT"
        g.link(uv, node.inputs["Vector"])
        node.inputs["Location"].default_value = (offset[0], offset[1], 0.0)
        node.inputs["Rotation"].default_value = (0.0, 0.0, rotation)
        node.inputs["Scale"].default_value = (scale[0], scale[1], 1.0)
        if layer_index is not None and g.animation_properties:
            _set_prop(node, "mt_material_index", g.material_index)
            _set_prop(node, "mt_layer_index", layer_index)
        if animated:
            for kind, (socket_name, component) in ANIMATION_LAYER_PROPERTIES.items():
                if (kind, layer_index) in g.animation_properties:
                    socket = node.inputs[socket_name]
                    g.property_bindings[kind, layer_index] = [(socket.path_from_id("default_value"), component,
                                                              float(socket.default_value[component]))]
        uv = node.outputs["Vector"]
    if flip_image:
        uv = _flip_v(g, uv)
    return _flip_v(g, uv)


def _sampler_settings(ctx, binding):
    """(wrapU, wrapV, nearest) for a binding's sampler index; the index must exist."""
    index = _optional_int(binding.get("sampler"), -1)
    samplers = ctx.manifest.get("samplers") or []
    if not 0 <= index < len(samplers):
        raise PackageError("A texture binding names the absent sampler %d." % index)
    sampler = samplers[index]
    wrap_u = _enum(sampler.get("wrapU"), WRAP_MODES, "Repeat", "wrap mode")
    wrap_v = _enum(sampler.get("wrapV"), WRAP_MODES, "Repeat", "wrap mode")
    mag = _enum(sampler.get("magFilter"), TEXTURE_FILTERS, "Automatic", "texture filter")
    minification = _enum(sampler.get("minFilter"), TEXTURE_FILTERS, "Automatic", "texture filter")
    if mag == "Automatic":
        nearest = minification.startswith("Nearest")
    else:
        nearest = mag == "Nearest"
    return wrap_u, wrap_v, nearest


def _sample_binding(g, ctx, binding, layer_index=None, alpha_mode="CHANNEL_PACKED"):
    """Sample a binding's image; returns (rgb socket, alpha socket, image entry) or None when missing."""
    image_index = _optional_int(binding.get("image"), -1)
    if not 0 <= image_index < len(ctx.images):
        raise PackageError("A texture binding names the absent image %d." % image_index)
    if ctx.images[image_index] is None:
        ctx.missing.append(image_index)
        return None
    image = _image_variant(ctx, image_index, alpha_mode)
    entry = (ctx.manifest.get("images") or [])[image_index]
    container = str(entry.get("container") or "")
    wrap_u, wrap_v, nearest = _sampler_settings(ctx, binding)
    uv = _uv_socket(g, binding, container, layer_index)
    if wrap_u == wrap_v:
        texture = g.node("ShaderNodeTexImage", "image%d" % image_index)
        texture.image = image
        _set_prop(texture, "mt_source_binding", binding)
        texture.extension = BLENDER_EXTENSION[wrap_u]
        texture.interpolation = "Closest" if nearest else "Linear"
        g.link(uv, texture.inputs["Vector"])
        _set_prop(texture, "mt_sampler", "closest" if nearest else "linear")
        return texture.outputs["Color"], texture.outputs["Alpha"], entry
    group = _wrap_sampler_group(image, wrap_u, wrap_v, nearest)
    texture = g.node("ShaderNodeGroup", "sampler%d" % image_index)
    texture.node_tree = group
    _set_prop(texture, "mt_source_binding", binding)
    g.link(uv, texture.inputs["Vector"])
    _set_prop(texture, "mt_sampler", "base_level_nearest" if nearest else "base_level_bilinear")
    return texture.outputs["Color"], texture.outputs["Alpha"], entry


def _srgb_encode_value(x):
    """Python mirror of the mt_srgb_encode group for one constant channel."""
    x = max(float(x), 0.0)
    return 12.92 * x if x < 0.0031308 else 1.055 * math.pow(x, 1.0 / 2.4) - 0.055


def _srgb_decode_value(x):
    """Python mirror of the mt_srgb_decode group for one constant channel."""
    x = max(float(x), 0.0)
    return x / 12.92 if x < 0.04045 else math.pow((x + 0.055) / 1.055, 2.4)
