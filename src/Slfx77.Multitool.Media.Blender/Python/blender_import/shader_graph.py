# SPDX-License-Identifier: 0BSD
"""Shader graph for the Multitool Blender importer."""

import bpy

from .contract import PackageError


# ---------------------------------------------------------------------------
# Material enums (names match the Core enums; matching is case-insensitive)
# ---------------------------------------------------------------------------


LAYER_ROLES = ("BaseColor", "Normal", "Specular", "SpecularColor", "Glow", "Parallax",
               "Environment", "EnvironmentMask", "Detail", "Dark", "Decal", "LightMap",
               "Occlusion", "MetallicRoughness", "Transmission", "Clearcoat", "ClearcoatRoughness", "ClearcoatNormal")
BLEND_INPUTS = ("Zero", "SourceColor", "DestinationColor", "SourceAlpha",
                "DestinationAlpha", "SourceAlphaSaturate")
BLEND_OPERATIONS = ("Add", "Subtract", "ReverseSubtract", "Min", "Max")
COMPARE_FUNCTIONS = ("Never", "Less", "Equal", "LessEqual", "Greater", "NotEqual",
                     "GreaterEqual", "Always")
TEXTURE_CHANNELS = ("Red", "Green", "Blue", "Alpha", "Zero", "One")
WRAP_MODES = ("Repeat", "ClampToEdge", "MirroredRepeat")
TEXTURE_FILTERS = ("Automatic", "Nearest", "Linear", "NearestMipmapNearest",
                   "LinearMipmapNearest", "NearestMipmapLinear", "LinearMipmapLinear")
ALPHA_MODES = ("Opaque", "Mask", "Blend", "Additive", "Subtractive")
LIGHTING_MODELS = ("Lambert", "MetallicRoughness", "Phong", "BlinnPhong")
CULL_MODES = ("None", "Front", "Back", "FrontAndBack")
FACE_WINDINGS = ("CounterClockwise", "Clockwise")
STENCIL_DRAW_MODES = ("CounterClockwise", "Clockwise", "Both")
VERTEX_COLOR_SOURCES = ("Ignore", "Emissive", "AmbientDiffuse")
VERTEX_LIGHTING_MODES = ("Emissive", "EmissiveAmbientDiffuse")
NORMAL_GREENS = ("Up", "Down")
COLOR_SPACES = ("Unknown", "Srgb", "Linear")
# Display-space blend records (renderState.blend.display): the writer's tokens, matched like every other manifest enum
# (so "scaled-power" reads as "scaledPower").
DISPLAY_FAMILIES = ("exact", "additive", "multiplicative", "over", "other")
DISPLAY_FIT_KINDS = ("exact", "one", "two", "anchored")
DISPLAY_LIT_FORMS = ("power", "scaledPower", "constant", "linear")
# Two Mix Shader factors, min(m, 1) and clamp(m - 1, 0, 1), realize a lit factor m up to this value.
DISPLAY_LIT_FACTOR_MAXIMUM = 2.0

# Which accumulator chain each layer role feeds; roles absent here are
# packed but left unwired (Degraded rows in the admission).
ROLE_CHAIN = {
    "BaseColor": "base", "Detail": "base", "Dark": "base", "Decal": "base", "LightMap": "base",
    "Glow": "glow", "Normal": "normal", "Specular": "specular",
    "SpecularColor": "specularColor", "MetallicRoughness": "metallicRoughness",
    "Occlusion": "occlusion", "Transmission": "transmission",
    "Clearcoat": "clearcoat", "ClearcoatRoughness": "clearcoatRoughness", "ClearcoatNormal": "clearcoatNormal",
}
BLENDER_EXTENSION = {"Repeat": "REPEAT", "ClampToEdge": "EXTEND", "MirroredRepeat": "MIRROR"}


# ---------------------------------------------------------------------------
# Node graph helpers
# ---------------------------------------------------------------------------


def _is_socket(value):
    """Whether a pipeline value is a live node socket rather than a constant."""
    return isinstance(value, bpy.types.NodeSocket)


def _enabled_socket(sockets, name):
    """Return the enabled socket with a repeated UI name (Mix has several). Moved from NMT."""
    for socket in sockets:
        if socket.name == name and socket.enabled:
            return socket
    return None


class _Graph:
    """Creates deterministically named nodes in one node tree and plugs values into inputs."""

    def __init__(self, tree, prefix):
        self.tree = tree
        self.prefix = prefix
        self._count = 0
        self.material_entry = None
        self.material_index = None
        self.animation_properties = set()
        self.property_bindings = {}

    def node(self, kind, name):
        """Create a node with a stable name and a cosmetic grid location."""
        node = self.tree.nodes.new(kind)
        self._count += 1
        node.name = node.label = "%s_%03d_%s" % (self.prefix, self._count, name)
        node.location = ((self._count % 10) * 240.0, -(self._count // 10) * 200.0)
        return node

    def link(self, output, input_socket):
        """Connect an output socket to an input socket."""
        self.tree.links.new(output, input_socket)

    def plug(self, value, input_socket):
        """Link a socket, or assign a constant scalar/tuple to the input's default."""
        if _is_socket(value):
            self.link(value, input_socket)
            return
        kind = input_socket.type
        if kind == "VALUE":
            input_socket.default_value = float(value)
        elif kind == "VECTOR":
            components = _as_components(value, 3)
            input_socket.default_value = components
        elif kind == "RGBA":
            components = _as_components(value, 4)
            input_socket.default_value = components
        else:
            raise PackageError("Cannot assign a constant to a %s socket." % kind)

    def math(self, operation, a, b=None, clamp=False, name=None):
        """A Math node; returns its Value output."""
        node = self.node("ShaderNodeMath", name or operation.lower())
        node.operation = operation
        node.use_clamp = clamp
        self.plug(a, node.inputs[0])
        if b is not None:
            self.plug(b, node.inputs[1])
        return node.outputs["Value"]

    def vmath(self, operation, a, b=None, name=None):
        """A Vector Math node; returns its Vector output."""
        node = self.node("ShaderNodeVectorMath", name or operation.lower())
        node.operation = operation
        self.plug(a, node.inputs[0])
        if b is not None:
            self.plug(b, node.inputs[1])
        return node.outputs["Vector"]

    def vscale(self, vector, scalar):
        """Vector Math SCALE: vector times a scalar socket or constant."""
        node = self.node("ShaderNodeVectorMath", "scale")
        node.operation = "SCALE"
        self.plug(vector, node.inputs[0])
        self.plug(scalar, node.inputs["Scale"])
        return node.outputs["Vector"]

    def combine(self, x, y, z):
        """Combine XYZ from three scalar values."""
        node = self.node("ShaderNodeCombineXYZ", "combine")
        self.plug(x, node.inputs["X"])
        self.plug(y, node.inputs["Y"])
        self.plug(z, node.inputs["Z"])
        return node.outputs["Vector"]

    def separate(self, vector):
        """Separate a color/vector value into (x, y, z) sockets."""
        node = self.node("ShaderNodeSeparateXYZ", "separate")
        self.plug(vector, node.inputs["Vector"])
        return node.outputs["X"], node.outputs["Y"], node.outputs["Z"]


def _as_components(value, count):
    """Expand a scalar or tuple into ``count`` float components (alpha defaults to 1)."""
    if isinstance(value, (int, float)):
        return tuple([float(value)] * 3 + [1.0])[:count] if count == 4 else tuple([float(value)] * count)
    values = [float(component) for component in value]
    if len(values) == count:
        return tuple(values)
    if len(values) == 3 and count == 4:
        return tuple(values + [1.0])
    if len(values) == 4 and count == 3:
        return tuple(values[:3])
    raise PackageError("Cannot expand %d components into %d." % (len(values), count))


# Value algebra: a value is a NodeSocket, a float (scalar), or a 3-tuple (RGB).
# Constant inputs fold in Python doubles; sockets create nodes.


def _mul_rgb(g, a, b):
    if not _is_socket(a) and not _is_socket(b):
        return tuple(x * y for x, y in zip(_as_components(a, 3), _as_components(b, 3)))
    if not _is_socket(b) and _as_components(b, 3) == (1.0, 1.0, 1.0):
        return a
    if not _is_socket(a) and _as_components(a, 3) == (1.0, 1.0, 1.0):
        return b
    return g.vmath("MULTIPLY", a, b)


def _add_rgb(g, a, b):
    if not _is_socket(a) and not _is_socket(b):
        return tuple(x + y for x, y in zip(_as_components(a, 3), _as_components(b, 3)))
    if not _is_socket(b) and _as_components(b, 3) == (0.0, 0.0, 0.0):
        return a
    if not _is_socket(a) and _as_components(a, 3) == (0.0, 0.0, 0.0):
        return b
    return g.vmath("ADD", a, b)


def _sub_rgb(g, a, b):
    if not _is_socket(a) and not _is_socket(b):
        return tuple(x - y for x, y in zip(_as_components(a, 3), _as_components(b, 3)))
    if not _is_socket(b) and _as_components(b, 3) == (0.0, 0.0, 0.0):
        return a
    return g.vmath("SUBTRACT", a, b)


def _min_rgb(g, a, b):
    if not _is_socket(a) and not _is_socket(b):
        return tuple(min(x, y) for x, y in zip(_as_components(a, 3), _as_components(b, 3)))
    return g.vmath("MINIMUM", a, b)


def _max_rgb(g, a, b):
    if not _is_socket(a) and not _is_socket(b):
        return tuple(max(x, y) for x, y in zip(_as_components(a, 3), _as_components(b, 3)))
    return g.vmath("MAXIMUM", a, b)


def _scale_rgb(g, rgb, scalar):
    """RGB value times a scalar value."""
    if not _is_socket(rgb) and not _is_socket(scalar):
        return tuple(x * float(scalar) for x in _as_components(rgb, 3))
    if not _is_socket(scalar) and float(scalar) == 1.0:
        return rgb
    return g.vscale(rgb, scalar)


def _clamp_rgb(g, rgb):
    if not _is_socket(rgb):
        return tuple(min(1.0, max(0.0, x)) for x in _as_components(rgb, 3))
    return _min_rgb(g, _max_rgb(g, rgb, (0.0, 0.0, 0.0)), (1.0, 1.0, 1.0))


def _broadcast(g, scalar):
    """A scalar value as an RGB value."""
    if not _is_socket(scalar):
        value = float(scalar)
        return (value, value, value)
    return g.combine(scalar, scalar, scalar)


def _component(g, rgb, index):
    """One RGB component as a scalar value."""
    if not _is_socket(rgb):
        return _as_components(rgb, 3)[index]
    return g.separate(rgb)[index]


def _mul_f(g, a, b):
    if not _is_socket(a) and not _is_socket(b):
        return float(a) * float(b)
    if not _is_socket(b) and float(b) == 1.0:
        return a
    if not _is_socket(a) and float(a) == 1.0:
        return b
    return g.math("MULTIPLY", a, b)


def _add_f(g, a, b):
    if not _is_socket(a) and not _is_socket(b):
        return float(a) + float(b)
    if not _is_socket(b) and float(b) == 0.0:
        return a
    if not _is_socket(a) and float(a) == 0.0:
        return b
    return g.math("ADD", a, b)


def _sub_f(g, a, b):
    if not _is_socket(a) and not _is_socket(b):
        return float(a) - float(b)
    if not _is_socket(b) and float(b) == 0.0:
        return a
    return g.math("SUBTRACT", a, b)


def _min_f(g, a, b):
    if not _is_socket(a) and not _is_socket(b):
        return min(float(a), float(b))
    return g.math("MINIMUM", a, b)


def _max_f(g, a, b):
    if not _is_socket(a) and not _is_socket(b):
        return max(float(a), float(b))
    return g.math("MAXIMUM", a, b)


def _clamp_f(g, value):
    if not _is_socket(value):
        return min(1.0, max(0.0, float(value)))
    node = g.node("ShaderNodeClamp", "clamp")
    node.clamp_type = "MINMAX"
    g.link(value, node.inputs["Value"])
    node.inputs["Min"].default_value = 0.0
    node.inputs["Max"].default_value = 1.0
    return node.outputs["Result"]
