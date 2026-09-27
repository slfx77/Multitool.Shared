# SPDX-License-Identifier: 0BSD
"""Exercise the importer's display-space blend graph (renderState.blend.display) without Blender.

Each family's graph is built by the importer's own functions (_material_blend, _display_record,
_display_blend_closure and the helpers they call) on a mock node tree, and the tree is then EVALUATED node by node
(links, operations, clamp flags and the defaults stored on each socket; never the record it was built from) at a grid of
straight texels, and composited over a grid of destinations. The result must equal the reference math within
0.05/255, and every grid point must stay within the record's reported bound of Gamebryo's display-encoded blend.

Reference math: restated from BMT tools/scripts/gate1a/blender/display_blend_math.py (0BSD; committed with
display_blend_constants.json in BMT 79b6a95e), the module the display-blend probe judged Blender 5.1's renders against
(Cycles and EEVEE both within 1/255). Display records: set B of that constants file, as the C# writer
(BlendDisplayConstants) emits them, plus the forms no FNV pair draws under set B: set A's two-node fit (an untabulated
candidate), set K's one-node fit and scaled-power curve (owner decision D1's alternative), and the generic linear lit
curve (every other lit-scaled equation; its exponents and bounds from TestOutput/gap-impl-20260927/display-blend/derive/
review_fixes2_mirror.json). Controls: a record with a planted parameter change must miss the unchanged reference by more
than the tolerance, so the comparison can fail. SpecularAnimationGateTests runs the importer's specular-color animation
gate on the four equations C# BlendPropertyAnimationTests.SpecularGateFollowsTheLitCurve pins (review fixes 2,
finding 1).
"""

import ast
import math
from pathlib import Path
import types
import unittest

IMPORTER = Path(__file__).resolve().parents[3] / "src/Slfx77.Multitool.Media.Blender/Python/import_model.py"
TOLERANCE = 0.05 / 255.0
FUNCTIONS = frozenset({
    "PackageError", "_Graph", "_is_socket", "_as_components", "_enum", "_vec", "_add_f", "_sub_f", "_mul_f", "_min_f",
    "_max_f", "_clamp_f", "_srgb_encode_channel", "_srgb_decode_channel", "_srgb_encode_value", "_srgb_decode_value",
    "_emission_closure", "_transparent_closure", "_add_closures", "_mix_closures", "_principled_closure", "_Surface",
    "_blend_term", "_blend_component", "_compile_blend_state", "_portable_blend_terms", "_material_blend",
    "_display_number", "_display_record", "_nonzero", "_div_f", "_pow_f", "_clamp_range_f", "_srgb_encode_f",
    "_srgb_decode_f", "_poly_f", "_value_node", "_separate_color", "_display_color", "_display_fit_channel",
    "_display_lit_factors", "_scaled_closure", "_display_blend_route", "_display_blend_closure", "_uniform_source_scale",
    "_specular_reaches_output", "_animation_channel_target", "_animation_integer", "_material_layers"})
CONSTANTS = frozenset({"DISPLAY_FAMILIES", "DISPLAY_FIT_KINDS", "DISPLAY_LIT_FORMS", "DISPLAY_LIT_FACTOR_MAXIMUM",
                       "BLEND_INPUTS", "BLEND_OPERATIONS", "ALPHA_MODES", "_BLEND_SIGNS", "ANIMATION_COLOR_PROPERTIES",
                       "ANIMATION_LAYER_PROPERTIES", "ANIMATION_PROPERTY_KINDS", "LIGHTING_MODELS", "ROLE_CHAIN"})


# ----------------------------------------------------------------------------------------------------------------------
# Reference math (display_blend_math, restated)
# ----------------------------------------------------------------------------------------------------------------------


def enc(x):
    x = max(float(x), 0.0)
    return 12.92 * x if x < 0.0031308 else 1.055 * math.pow(x, 1.0 / 2.4) - 0.055


def lin(x):
    x = max(float(x), 0.0)
    return x / 12.92 if x < 0.04045 else math.pow((x + 0.055) / 1.055, 2.4)


def clamp(x, lo=0.0, hi=1.0):
    return min(hi, max(lo, float(x)))


def factor(name, cs, a):
    return {"ONE": 1.0, "ZERO": 0.0, "SRC_COLOR": cs, "INV_SRC_COLOR": 1.0 - cs, "SRC_ALPHA": a, "INV_SRC_ALPHA": 1.0 - a}[name]


def k_terms(pair, cs, a):
    source, destination = pair.split("/")
    return factor(source, cs, a) * cs, factor(destination, cs, a)


def fit_terms(fit, k0, k1):
    form = fit["kind"]
    if form == "exact":
        return lin(clamp(k0)), float(k1)
    if form == "one":
        return max(lin(clamp(k0 + fit["xa"])) - lin(fit["xa"]), 0.0), 1.0
    x1, x2, tmax = fit["x1"], fit["x2"], fit["tmax"]
    if form == "anchored":
        saturation = (1.0 - k0) / k1 if k1 != 0.0 else 0.0
        x2 = max(min(x2, x1 + fit["frac"] * max(saturation - x1, 0.0)), x1 + fit["guard"])
    y1, y2 = lin(clamp(k0 + k1 * x1)), lin(clamp(k0 + k1 * x2))
    t = clamp((y2 - y1) / (lin(x2) - lin(x1)), 0.0, tmax)
    return max(y1 - t * lin(x1), 0.0), t


def lit_terms(lit, a):
    a = clamp(a)
    if lit["form"] == "power":
        return math.pow(a, lit["p"]), math.pow(1.0 - a, lit["p"])
    if lit["form"] == "scaled-power":
        return (min(lit["mmax"], lit["s"] * math.pow(a, lit["p"])),
                min(lit["tmax"], 1.0 + lit["q"] * math.pow(a, lit["r"])))
    if lit["form"] == "linear":
        return (math.pow(max(lit["m"] + lit["mAlpha"] * a, 0.0), lit["p"]),
                math.pow(max(lit["tau"] + lit["tauAlpha"] * a, 0.0), lit["p"]))
    return lit["m"], lit["tau"]


def display(linear):
    return clamp(enc(linear))


# ----------------------------------------------------------------------------------------------------------------------
# Set B display records (display_blend_constants.json, BMT 79b6a95e) as the writer emits them
# ----------------------------------------------------------------------------------------------------------------------


def anchored(x1, x2, tmax, frac):
    return {"kind": "anchored", "x1": x1, "x2": x2, "tmax": tmax, "frac": frac, "guard": 0.0625}


OVER = {"family": "over", "fit": anchored(0.1004, 0.7991, 1.25, 0.6905), "bound": 14.1854 / 255,
        "lit": {"form": "power", "p": 1.5, "bound": 36.4189 / 255}}
ADDITIVE_FIT = anchored(0.0512, 0.5928, 8.0, 0.6925)
MULTIPLICATIVE_FIT = anchored(0.0625, 0.7261, 1.0, 0.2741)
RECORDS = {
    "SRC_ALPHA/INV_SRC_ALPHA": OVER,
    "SRC_ALPHA/ONE": {"family": "additive", "fit": ADDITIVE_FIT, "bound": 13.1153 / 255,
                      "lit": {"form": "scaled-power", "p": 1.86099, "s": 1.44203, "mmax": 2.0, "tmax": 8.0, "q": 0.56066,
                              "r": 1.0, "bound": 45.5909 / 255}},
    "ZERO/SRC_COLOR": {"family": "multiplicative", "fit": MULTIPLICATIVE_FIT, "bound": 4.1849 / 255},
    "ONE/ONE": {"family": "additive", "fit": ADDITIVE_FIT, "bound": 13.1153 / 255,
                "lit": {"form": "constant", "m": 1.5284, "tau": 1.5284, "bound": 43.637 / 255}},
    "ONE/ZERO": {"family": "exact", "fit": {"kind": "exact"}, "bound": 0.0,
                 "lit": {"form": "constant", "m": 1.0, "tau": 0.0, "bound": 0.0}},
    "SRC_COLOR/ONE": {"family": "additive", "fit": ADDITIVE_FIT, "bound": 13.1153 / 255},
    "ZERO/INV_SRC_ALPHA": {"family": "multiplicative", "fit": MULTIPLICATIVE_FIT, "bound": 4.1849 / 255},
    "SRC_COLOR/SRC_COLOR": {"family": "other", "fit": anchored(0.0642, 0.7712, 8.0, 0.6791), "bound": 15.9039 / 255},
    "SRC_ALPHA/SRC_COLOR": {"family": "other", "fit": anchored(0.0631, 0.7863, 8.0, 0.6794), "bound": 16.1405 / 255},
    "SRC_COLOR/ZERO": {"family": "exact", "fit": {"kind": "exact"}, "bound": 0.0},
    "ZERO/ZERO": {"family": "exact", "fit": {"kind": "exact"}, "bound": 0.0},
    # two lit-scaled equations outside the FNV eleven: premultiplied over, untabulated (it draws the SRC_ALPHA/SRC_COLOR
    # candidate, 16.1935/255; review_fixes_mirror.json) with the generic linear lit curve at exponent 1 (80.1618/255: it is
    # ONE/ONE at As 0, so every exponent measures the same there and 1 wins the tie), and SRC_ALPHA/ZERO, exact unlit with
    # the generic linear lit curve at its chosen exponent 2.07 (6.9032/255, where exponent 1 measured 73.2697); both lit
    # bounds grid-measured by the C# routine and exponent search (review_fixes2_mirror.json)
    "ONE/INV_SRC_ALPHA": {"family": "other", "fit": anchored(0.0631, 0.7863, 8.0, 0.6794), "bound": 16.1935 / 255,
                          "lit": {"form": "linear", "p": 1.0, "m": 1.0, "tau": 1.0, "mAlpha": 0.0, "tauAlpha": -1.0,
                                  "bound": 80.1618 / 255}},
    "SRC_ALPHA/ZERO": {"family": "exact", "fit": {"kind": "exact"}, "bound": 0.0,
                       "lit": {"form": "linear", "p": 2.07, "m": 0.0, "tau": 0.0, "mAlpha": 1.0, "tauAlpha": 0.0,
                               "bound": 6.9032 / 255}},
}
# Forms the set-B FNV records never draw, each on a pair its bound holds for: set A's two-node fit on SRC_ALPHA/INV_SRC_ALPHA
# (the untabulated candidate of last resort; set A pin 14.9172/255), set K's one-node fit on ONE/ONE (xa 0, pin
# 80.1618/255) and set K's scaled-power lit curve on SRC_ALPHA/ONE (s 1, p 1, mmax 1, q 0, tmax 1: today's lit graph,
# pin 80.1618/255). display_blend_constants.json sets A and K.
EXTRA_RECORDS = [
    ("two", "SRC_ALPHA/INV_SRC_ALPHA", {"family": "other", "fit": {"kind": "two", "x1": 0.1015, "x2": 0.7895, "tmax": 1.0},
                                        "bound": 14.9172 / 255}),
    ("one", "ONE/ONE", {"family": "additive", "fit": {"kind": "one", "xa": 0.0}, "bound": 80.1618 / 255,
                        "lit": {"form": "constant", "m": 1.0, "tau": 1.0, "bound": 80.1618 / 255}}),
    ("set K lit", "SRC_ALPHA/ONE", {"family": "additive", "fit": {"kind": "one", "xa": 0.0}, "bound": 80.1618 / 255,
                                    "lit": {"form": "scaled-power", "p": 1.0, "s": 1.0, "mmax": 1.0, "tmax": 1.0, "q": 0.0,
                                            "r": 1.0, "bound": 80.1618 / 255}}),
]
NIF_FACTORS = {  # the render-state factors BMT's NIF reader writes (probe_builders.NIF_FACTORS)
    "ONE": {"constant": [1, 1, 1, 1], "scale": [0, 0, 0, 0], "input": "Zero"},
    "ZERO": {"constant": [0, 0, 0, 0], "scale": [0, 0, 0, 0], "input": "Zero"},
    "SRC_COLOR": {"constant": [0, 0, 0, 0], "scale": [1, 1, 1, 1], "input": "SourceColor"},
    "INV_SRC_COLOR": {"constant": [1, 1, 1, 1], "scale": [-1, -1, -1, -1], "input": "SourceColor"},
    "SRC_ALPHA": {"constant": [0, 0, 0, 0], "scale": [1, 1, 1, 1], "input": "SourceAlpha"},
    "INV_SRC_ALPHA": {"constant": [1, 1, 1, 1], "scale": [-1, -1, -1, -1], "input": "SourceAlpha"},
}
COLOR_GRID = [i / 16.0 for i in range(17)] + [0.999, 0.0031]
ALPHA_GRID = [i / 8.0 for i in range(9)] + [0.2, 0.79]
DESTINATION_GRID = [i / 32.0 for i in range(33)]


def material(pair, record, unlit=True):
    """A manifest material entry with the NIF-shaped render-state blend and its display record."""
    source, destination = pair.split("/")
    equation = {"sourceFactor": NIF_FACTORS[source], "destinationFactor": NIF_FACTORS[destination], "operation": "Add",
                "clamp": True}
    blend = {"colorEquation": equation, "alphaEquation": dict(equation), "enabled": True}
    if record is not None:
        blend["display"] = record
    return {"name": pair, "alphaMode": "Blend", "unlit": unlit, "renderState": {"blend": blend}}


def texel(cs):
    """Three distinct display-encoded channels from one grid value, so the channels are checked independently."""
    return (cs, 1.0 - cs, 0.5 * cs + 0.25)


# ----------------------------------------------------------------------------------------------------------------------
# Mock node tree and evaluator
# ----------------------------------------------------------------------------------------------------------------------


class NodeSocket:
    """The fake bpy.types.NodeSocket: the importer's _is_socket is an isinstance test against this class."""

    def __init__(self, node, name, kind, default=None):
        self.node = node
        self.name = name
        self.type = kind
        self.default_value = default
        self.links = []

    @property
    def is_linked(self):
        return bool(self.links)


class Sockets(list):
    """Sockets addressable by index or by (first) name, as Blender's collections are."""

    def __getitem__(self, key):
        if isinstance(key, str):
            for socket in self:
                if socket.name == key:
                    return socket
            raise KeyError(key)
        return list.__getitem__(self, key)


RGBA_WHITE = (1.0, 1.0, 1.0, 1.0)
NODE_SPECS = {
    "ShaderNodeMath": ([("Value", "VALUE", 0.5)] * 3, [("Value", "VALUE")]),
    "ShaderNodeClamp": ([("Value", "VALUE", 1.0), ("Min", "VALUE", 0.0), ("Max", "VALUE", 1.0)], [("Result", "VALUE")]),
    "ShaderNodeValue": ([], [("Value", "VALUE")]),
    "ShaderNodeSeparateColor": ([("Color", "RGBA", (0.8, 0.8, 0.8, 1.0))], [("Red", "VALUE"), ("Green", "VALUE"), ("Blue", "VALUE")]),
    "ShaderNodeCombineColor": ([("Red", "VALUE", 0.0), ("Green", "VALUE", 0.0), ("Blue", "VALUE", 0.0)], [("Color", "RGBA")]),
    "ShaderNodeEmission": ([("Color", "RGBA", RGBA_WHITE), ("Strength", "VALUE", 1.0)], [("Emission", "SHADER")]),
    "ShaderNodeBsdfTransparent": ([("Color", "RGBA", RGBA_WHITE)], [("BSDF", "SHADER")]),
    "ShaderNodeAddShader": ([("Shader", "SHADER", None), ("Shader", "SHADER", None)], [("Shader", "SHADER")]),
    "ShaderNodeMixShader": ([("Fac", "VALUE", 0.5), ("Shader", "SHADER", None), ("Shader", "SHADER", None)], [("Shader", "SHADER")]),
    "ShaderNodeBsdfPrincipled": ([("Base Color", "RGBA", RGBA_WHITE), ("Metallic", "VALUE", 0.0), ("Roughness", "VALUE", 0.5),
                                  ("IOR", "VALUE", 1.5), ("Alpha", "VALUE", 1.0), ("Normal", "VECTOR", (0.0, 0.0, 0.0)),
                                  ("Specular IOR Level", "VALUE", 0.5), ("Specular Tint", "RGBA", RGBA_WHITE),
                                  ("Transmission Weight", "VALUE", 0.0), ("Emission Color", "RGBA", (0.0, 0.0, 0.0, 1.0)),
                                  ("Emission Strength", "VALUE", 0.0)], [("BSDF", "SHADER")]),
    "TestTexture": ([], [("Color", "RGBA"), ("Alpha", "VALUE")]),
}


class Node:
    """A node with its declared sockets; the attributes the importer sets are plain fields."""

    def __init__(self, kind):
        if kind not in NODE_SPECS:
            raise KeyError("the mock tree has no %s" % kind)
        inputs, outputs = NODE_SPECS[kind]
        self.bl_idname = kind
        self.inputs = Sockets(NodeSocket(self, name, socket_type, default) for name, socket_type, default in inputs)
        self.outputs = Sockets(NodeSocket(self, name, socket_type) for name, socket_type in outputs)
        self.operation = None
        self.use_clamp = False
        self.clamp_type = "MINMAX"
        self.mode = "RGB"
        self.name = self.label = kind
        self.location = (0.0, 0.0)


class Nodes(list):
    def new(self, kind):
        node = Node(kind)
        self.append(node)
        return node


class Links:
    def new(self, output, input_socket):
        link = types.SimpleNamespace(from_socket=output, to_socket=input_socket)
        input_socket.links = [link]
        output.links.append(link)
        return link


class Tree:
    def __init__(self):
        self.nodes = Nodes()
        self.links = Links()


class Evaluator:
    """Evaluates the tree for one straight texel: every link, operation, clamp flag and stored default is read back from
    the tree. A closure is {'E': rgb, 'T': rgb, 'lit': weight}; a cell composites E + lit * L + T * lin(Cd)."""

    MATH = {"ADD": lambda a, b: a + b, "SUBTRACT": lambda a, b: a - b, "MULTIPLY": lambda a, b: a * b,
            "DIVIDE": lambda a, b: a / b if b != 0.0 else 0.0,
            "POWER": lambda a, b: math.pow(a, b) if a > 0.0 or (a == 0.0 and b > 0.0) else (1.0 if b == 0.0 else 0.0),
            "MINIMUM": min, "MAXIMUM": max, "LESS_THAN": lambda a, b: 1.0 if a < b else 0.0}

    def __init__(self, color_linear, alpha):
        self.color = [float(v) for v in color_linear]
        self.alpha = float(alpha)
        self.memo = {}

    def input(self, node, key):
        socket = node.inputs[key]
        if socket.links:
            return self.output(socket.links[0].from_socket)
        value = socket.default_value
        if isinstance(value, (tuple, list)):
            return [float(v) for v in value][:3]
        return None if value is None else float(value)

    @staticmethod
    def scalar(value):
        if isinstance(value, (list, dict)):
            raise TypeError("a color or closure reached a scalar input")
        return float(value)

    @staticmethod
    def rgb(value):
        return [float(v) for v in value[:3]] if isinstance(value, list) else [float(value)] * 3

    def output(self, socket):
        key = id(socket)
        if key not in self.memo:
            self.memo[key] = self.evaluate(socket.node, socket.name)
        return self.memo[key]

    @staticmethod
    def closure(e=None, t=None, lit=0.0):
        return {"E": e or [0.0, 0.0, 0.0], "T": t or [0.0, 0.0, 0.0], "lit": float(lit)}

    def evaluate(self, node, name):
        kind = node.bl_idname
        if kind == "ShaderNodeMath":
            result = self.MATH[node.operation](self.scalar(self.input(node, 0)), self.scalar(self.input(node, 1)))
            return min(1.0, max(0.0, result)) if node.use_clamp else result
        if kind == "ShaderNodeClamp":
            if node.clamp_type != "MINMAX":
                raise ValueError(node.clamp_type)
            value, low, high = (self.scalar(self.input(node, key)) for key in ("Value", "Min", "Max"))
            return min(high, max(low, value))
        if kind == "ShaderNodeValue":
            return float(node.outputs[0].default_value)
        if kind == "TestTexture":
            return list(self.color) if name == "Color" else self.alpha
        if kind == "ShaderNodeSeparateColor":
            if node.mode != "RGB":
                raise ValueError(node.mode)
            return self.rgb(self.input(node, "Color"))[["Red", "Green", "Blue"].index(name)]
        if kind == "ShaderNodeCombineColor":
            if node.mode != "RGB":
                raise ValueError(node.mode)
            return [self.scalar(self.input(node, key)) for key in ("Red", "Green", "Blue")]
        if kind == "ShaderNodeEmission":
            strength = self.scalar(self.input(node, "Strength"))
            return self.closure(e=[c * strength for c in self.rgb(self.input(node, "Color"))])
        if kind == "ShaderNodeBsdfTransparent":
            return self.closure(t=self.rgb(self.input(node, "Color")))
        if kind == "ShaderNodeBsdfPrincipled":
            return self.closure(lit=1.0)
        if kind == "ShaderNodeAddShader":
            if not node.inputs[0].links or not node.inputs[1].links:
                raise ValueError("an Add Shader with an empty input")
            a, b = (self.output(node.inputs[k].links[0].from_socket) for k in (0, 1))
            return self.closure([x + y for x, y in zip(a["E"], b["E"])], [x + y for x, y in zip(a["T"], b["T"])],
                                a["lit"] + b["lit"])
        if kind == "ShaderNodeMixShader":
            weight = min(1.0, max(0.0, self.scalar(self.input(node, "Fac"))))
            out = self.closure()
            for share, index in ((1.0 - weight, 1), (weight, 2)):
                if node.inputs[index].links:
                    c = self.output(node.inputs[index].links[0].from_socket)
                    out = self.closure([x + share * y for x, y in zip(out["E"], c["E"])],
                                       [x + share * y for x, y in zip(out["T"], c["T"])], out["lit"] + share * c["lit"])
            return out
        raise KeyError("the evaluator cannot evaluate %s" % kind)


def load_importer():
    """The importer's named definitions and constants, with ``bpy`` a stub exposing only the socket type."""
    parsed = ast.parse(IMPORTER.read_text(encoding="utf-8-sig"), filename=str(IMPORTER))
    selected = [node for node in parsed.body if isinstance(node, (ast.FunctionDef, ast.ClassDef)) and node.name in FUNCTIONS]
    missing = FUNCTIONS - {node.name for node in selected}
    if missing:
        raise AssertionError("The importer no longer exposes: %s." % sorted(missing))
    constants = [node for node in parsed.body if isinstance(node, ast.Assign)
                 and all(isinstance(target, ast.Name) and target.id in CONSTANTS for target in node.targets)]
    namespace = {"math": math, "bpy": types.SimpleNamespace(types=types.SimpleNamespace(NodeSocket=NodeSocket))}
    exec(compile(ast.Module(body=constants + selected, type_ignores=[]), str(IMPORTER), "exec"), namespace)
    return namespace


class Built:
    """One material's display graph, built by the importer on a mock tree over a test texture, or, with ``constant``
    (a straight texel in display units plus an alpha), over constant inputs as an untextured material gives it: every
    term then folds in Python."""

    def __init__(self, module, entry, lit=False, constant=None):
        self.tree = Tree()
        graph = module["_Graph"](self.tree, "mt")
        texture = self.tree.nodes.new("TestTexture")
        surface = module["_Surface"]()
        if constant is None:
            surface.base_rgb = texture.outputs["Color"]
            surface.alpha = texture.outputs["Alpha"]
        else:
            color, alpha = constant
            surface.base_rgb = tuple(lin(c) for c in color)
            surface.alpha = float(alpha)
        surface.lit = lit
        emission, transmission, self.record = module["_material_blend"](entry)
        display = module["_display_record"](self.record["display"], entry["name"])
        self.closure = module["_display_blend_closure"](graph, surface, surface.base_rgb, emission, transmission,
                                                        display, self.record)

    def evaluate(self, color_display, alpha):
        """The closure at a straight texel given in display units."""
        return Evaluator([lin(c) for c in color_display], alpha).output(self.closure)


def worst_against_reference(built, pair, record):
    """(largest |graph - reference drawn|, largest |graph - Gamebryo|) over the grids, per channel, in display units."""
    worst_reference = worst_gamebryo = 0.0
    for cs in COLOR_GRID:
        for a in ALPHA_GRID:
            channels = texel(cs)
            closure = built.evaluate(channels, a)
            for c, channel in enumerate(channels):
                k0, k1 = k_terms(pair, channel, a)
                e, t = fit_terms(record["fit"], k0, k1)
                for cd in DESTINATION_GRID:
                    got = display(closure["E"][c] + closure["T"][c] * lin(cd))
                    worst_reference = max(worst_reference, abs(got - display(e + t * lin(cd))))
                    worst_gamebryo = max(worst_gamebryo, abs(got - clamp(k0 + k1 * cd)))
    return worst_reference, worst_gamebryo


class DisplayBlendGraphTests(unittest.TestCase):
    """Every FNV pair's graph, unlit, against the reference math, plus the lit route, the Value-node rule and controls."""

    @classmethod
    def setUpClass(cls):
        cls.module = load_importer()

    def test_every_pair_draws_its_fit(self):
        """Unlit: the evaluated graph equals the declared fit within 0.05/255 and stays within the record's bound of
        Gamebryo on every grid point (the bound is a supremum, so a grid point above it is a defect)."""
        for pair, record in RECORDS.items():
            with self.subTest(pair=pair):
                built = Built(self.module, material(pair, record))
                reference, gamebryo = worst_against_reference(built, pair, record)
                self.assertLessEqual(reference, TOLERANCE)
                self.assertLessEqual(gamebryo, record["bound"] + 1e-12)
                self.assertEqual("display", built.record["route"])
                self.assertEqual(record, built.record["display"])

    def test_untabulated_and_set_k_forms_draw_their_fit(self):
        """The forms no set-B FNV record draws, unlit (review finding 4): set A's two-node fit (``two``, the untabulated
        candidate of last resort) and set K's one-node fit (``one``, D1's alternative) equal the reference within
        0.05/255 and stay within their pins of Gamebryo. Control: the same graphs judged against the set-B fit of the
        pair miss it, so a builder that ignored the record's form would fail."""
        for label, pair, record in EXTRA_RECORDS:
            with self.subTest(form=label, pair=pair):
                built = Built(self.module, material(pair, record))
                reference, gamebryo = worst_against_reference(built, pair, record)
                self.assertLessEqual(reference, TOLERANCE)
                self.assertLessEqual(gamebryo, record["bound"] + 1e-12)
                self.assertEqual("display", built.record["route"])
                wrong, _gamebryo = worst_against_reference(built, pair, RECORDS[pair])
                self.assertGreater(wrong, 1.0 / 255.0)

    def test_planted_fit_change_is_detected(self):
        """Control: each family's graph built from a record with a planted parameter change misses the unchanged
        reference by more than the tolerance, so the comparison above can fail."""
        plants = {"SRC_ALPHA/INV_SRC_ALPHA": ("x1", 0.05), "SRC_ALPHA/ONE": ("frac", -0.2), "ZERO/SRC_COLOR": ("x2", -0.2),
                  "SRC_COLOR/SRC_COLOR": ("tmax", -6.0), "SRC_ALPHA/SRC_COLOR": ("x1", 0.05)}
        for pair, (member, shift) in plants.items():
            with self.subTest(pair=pair, member=member):
                planted = dict(RECORDS[pair], fit=dict(RECORDS[pair]["fit"]))
                planted["fit"][member] += shift
                reference, _gamebryo = worst_against_reference(Built(self.module, material(pair, planted)), pair, RECORDS[pair])
                self.assertGreater(reference, 1.0 / 255.0)

    def test_lit_route_draws_the_curve(self):
        """Lit: m(As) times the lit closure plus tau(As); the evaluated weights equal the curve, a lit display color Ld
        composites to the reference within 0.05/255, and stays within the curve's lit bound of Gamebryo blending Ld.
        Covers every lit form: the three set-B curves, replace, set K's scaled-power curve and the generic linear curve
        (premultiplied over and SRC_ALPHA/ZERO)."""
        cases = [(pair, RECORDS[pair]) for pair in ("SRC_ALPHA/INV_SRC_ALPHA", "SRC_ALPHA/ONE", "ONE/ONE", "ONE/ZERO",
                                                     "ONE/INV_SRC_ALPHA", "SRC_ALPHA/ZERO")]
        cases += [(pair, record) for label, pair, record in EXTRA_RECORDS if "lit" in record]
        for pair, record in cases:
            with self.subTest(pair=pair, form=record["lit"]["form"]):
                built = Built(self.module, material(pair, record, unlit=False), lit=True)
                self.assertEqual("display-lit", built.record["route"])
                for a in ALPHA_GRID:
                    closure = built.evaluate((0.3, 0.6, 0.9), a)
                    m, tau = lit_terms(record["lit"], a)
                    self.assertAlmostEqual(m, closure["lit"], delta=1e-12)
                    self.assertEqual([0.0, 0.0, 0.0], closure["E"])
                    for c in range(3):
                        self.assertAlmostEqual(tau, closure["T"][c], delta=1e-12)
                    for level in (0.0, 0.2, 0.5, 0.7, 1.0):
                        k0, _k1 = k_terms(pair, level, a)
                        for cd in DESTINATION_GRID:
                            got = display(closure["lit"] * lin(level) + closure["T"][0] * lin(cd))
                            self.assertLessEqual(abs(got - display(m * lin(level) + tau * lin(cd))), TOLERANCE)
                            target = clamp(k0 + k_terms(pair, level, a)[1] * cd)
                            self.assertLessEqual(abs(got - target), record["lit"]["bound"] + 1e-12)

    def test_planted_lit_change_is_detected(self):
        """Control: the lit over curve built with p 1 (today's lit graph) misses the p 1.5 reference; the generic linear
        curve built with tauAlpha 0 (a transmission blind to the alpha) misses its reference; and SRC_ALPHA/ZERO's generic
        curve built with exponent 1 (the route before review fixes 2) misses its exponent-2.07 reference, so the POWER
        node the exponent adds is what the lit-route check above sees."""
        planted = dict(OVER, lit=dict(OVER["lit"], p=1.0))
        built = Built(self.module, material("SRC_ALPHA/INV_SRC_ALPHA", planted, unlit=False), lit=True)
        m, _tau = lit_terms(OVER["lit"], 0.5)
        got = built.evaluate((0.5, 0.5, 0.5), 0.5)["lit"]
        self.assertGreater(abs(display(got * lin(1.0)) - display(m * lin(1.0))), 1.0 / 255.0)
        record = RECORDS["ONE/INV_SRC_ALPHA"]
        linear = dict(record, lit=dict(record["lit"], tauAlpha=0.0))
        closure = Built(self.module, material("ONE/INV_SRC_ALPHA", linear, unlit=False), lit=True).evaluate((0.5, 0.5, 0.5), 0.5)
        m, tau = lit_terms(record["lit"], 0.5)
        drawn = display(closure["lit"] * lin(0.2) + closure["T"][0] * lin(0.5))
        self.assertGreater(abs(drawn - display(m * lin(0.2) + tau * lin(0.5))), 1.0 / 255.0)
        record = RECORDS["SRC_ALPHA/ZERO"]
        exponent_one = dict(record, lit=dict(record["lit"], p=1.0))
        closure = Built(self.module, material("SRC_ALPHA/ZERO", exponent_one, unlit=False), lit=True).evaluate((0.5, 0.5, 0.5), 0.5)
        m, _tau = lit_terms(record["lit"], 0.5)
        self.assertAlmostEqual(0.5, closure["lit"], delta=1e-12)
        self.assertGreater(abs(display(closure["lit"] * lin(1.0)) - display(m * lin(1.0))), 1.0 / 255.0)

    def test_lit_surface_without_a_curve_draws_the_unlit_fit(self):
        """A lit surface under a pair with no lit curve draws the unlit color through the fit (the admission reports
        the lost lighting)."""
        built = Built(self.module, material("SRC_COLOR/ONE", RECORDS["SRC_COLOR/ONE"], unlit=False), lit=True)
        self.assertEqual("display-lit-fallback", built.record["route"])
        reference, _gamebryo = worst_against_reference(built, "SRC_COLOR/ONE", RECORDS["SRC_COLOR/ONE"])
        self.assertLessEqual(reference, TOLERANCE)

    def test_transmission_above_one_never_becomes_a_socket_default(self):
        """THE RULE: lit ONE/ONE's constant tau 1.5284 reaches the Transparent BSDF through Value nodes and a Combine
        Color; no color input (RGBA socket) and no Combine Color input (a VALUE socket that becomes a color) anywhere in
        any family's tree holds a default outside [0, 1] unlinked (review finding 4: the sweep once skipped Combine
        Color's VALUE inputs)."""
        built = Built(self.module, material("ONE/ONE", RECORDS["ONE/ONE"], unlit=False), lit=True)
        transparent = [node for node in built.tree.nodes if node.bl_idname == "ShaderNodeBsdfTransparent"]
        self.assertEqual(1, len(transparent))
        feeding = transparent[0].inputs["Color"].links[0].from_socket.node
        self.assertEqual("ShaderNodeCombineColor", feeding.bl_idname)
        for name in ("Red", "Green", "Blue"):
            source = feeding.inputs[name].links[0].from_socket.node
            self.assertEqual("ShaderNodeValue", source.bl_idname)
            self.assertEqual(1.5284, source.outputs[0].default_value)
        cases = list(RECORDS.items()) + [(pair, record) for _label, pair, record in EXTRA_RECORDS]
        for pair, record in cases:
            for lit in (False, True):
                for constant in (None, (texel(0.8), 0.9)):
                    tree = Built(self.module, material(pair, record, unlit=not lit), lit=lit, constant=constant).tree
                    for node in tree.nodes:
                        for socket in node.inputs:
                            if socket.links or node.bl_idname == "ShaderNodeBsdfPrincipled":
                                continue
                            if socket.type == "RGBA" or node.bl_idname == "ShaderNodeCombineColor":
                                with self.subTest(pair=pair, lit=lit, constant=constant, node=node.bl_idname):
                                    values = socket.default_value if socket.type == "RGBA" else (socket.default_value,)
                                    self.assertTrue(all(0.0 <= v <= 1.0 for v in values))

    def test_untextured_transmission_above_one_arrives_through_value_nodes(self):
        """An untextured material folds its transmission to a constant (review finding 4): SRC_ALPHA/ONE at Cs 211/255 and
        As 243/255 folds T to 8, the set-B tmax, which must reach the Transparent BSDF through a Value node per channel
        into a Combine Color, never as a default; the emission folds to 0.640981 (the C# hand vector). Control: a Combine
        Color whose inputs held 8 as defaults would fail the Value-node assertion and the default sweep above."""
        cs, alpha = 211 / 255.0, 243 / 255.0
        record = RECORDS["SRC_ALPHA/ONE"]
        built = Built(self.module, material("SRC_ALPHA/ONE", record), constant=((cs, cs, cs), alpha))
        self.assertFalse(any(node.bl_idname == "TestTexture" and any(s.links for s in node.outputs) for node in built.tree.nodes))
        transparent = [node for node in built.tree.nodes if node.bl_idname == "ShaderNodeBsdfTransparent"]
        self.assertEqual(1, len(transparent))
        feeding = transparent[0].inputs["Color"].links[0].from_socket.node
        self.assertEqual("ShaderNodeCombineColor", feeding.bl_idname)
        for name in ("Red", "Green", "Blue"):
            source = feeding.inputs[name].links[0].from_socket.node
            self.assertEqual("ShaderNodeValue", source.bl_idname)
            self.assertEqual(8.0, source.outputs[0].default_value)
        closure = built.evaluate((cs, cs, cs), alpha)
        e, t = fit_terms(record["fit"], *k_terms("SRC_ALPHA/ONE", cs, alpha))
        self.assertEqual(8.0, t)
        for c in range(3):
            self.assertAlmostEqual(e, closure["E"][c], delta=1e-12)
            self.assertAlmostEqual(0.640981349, closure["E"][c], delta=1e-6)
            self.assertEqual(8.0, closure["T"][c])

    def test_missing_or_malformed_record_is_refused(self):
        """An enabled affine render-state blend without its display record, or with a lit factor the two Mix factors
        cannot realize, is a PackageError; a disabled blend needs none."""
        error = self.module["PackageError"]
        with self.assertRaises(error):
            self.module["_material_blend"](material("SRC_ALPHA/INV_SRC_ALPHA", None))
        malformed = dict(RECORDS["ONE/ONE"], lit=dict(RECORDS["ONE/ONE"]["lit"], m=2.5))
        with self.assertRaises(error):
            self.module["_material_blend"](material("ONE/ONE", malformed))
        unknown = dict(OVER, fit=dict(OVER["fit"], kind="spline"))
        with self.assertRaises(error):
            self.module["_material_blend"](material("SRC_ALPHA/INV_SRC_ALPHA", unknown))
        linear = RECORDS["ONE/INV_SRC_ALPHA"]
        # m's base reaching 2.5 or 2 raised past 2 by the exponent, a negative tau base, a missing member, and an
        # exponent that is missing or not positive
        for member, value in (("mAlpha", 1.5), ("tau", -0.5), ("tauAlpha", None), ("p", None), ("p", 0.0)):
            with self.subTest(member=member):
                broken = dict(linear, lit=dict(linear["lit"]))
                if value is None:
                    del broken["lit"][member]
                else:
                    broken["lit"][member] = value
                with self.assertRaises(error):
                    self.module["_material_blend"](material("ONE/INV_SRC_ALPHA", broken))
        doubled = dict(linear, lit=dict(linear["lit"], m=2.0, p=1.5))
        with self.assertRaises(error):
            self.module["_material_blend"](material("ONE/INV_SRC_ALPHA", doubled))
        self.module["_material_blend"](material("ONE/INV_SRC_ALPHA", dict(linear, lit=dict(linear["lit"], m=2.0))))
        disabled = material("SRC_ALPHA/INV_SRC_ALPHA", None)
        disabled["renderState"]["blend"]["enabled"] = False
        self.assertIsNone(self.module["_material_blend"](disabled)[0])


class SpecularAnimationGateTests(unittest.TestCase):
    """Review fixes 2, finding 1: the importer's specular-color animation gate (_specular_reaches_output, called from
    _animation_channel_target) mirrors C# DrawsLitClosure: an enabled affine render-state blend draws the lit closure
    exactly when its display record carries a lit curve. The four equations and their records are the ones C#
    BlendPropertyAnimationTests.SpecularGateFollowsTheLitCurve pins, as the writer emits them."""

    TWO = {"constant": [2, 2, 2, 2], "scale": [0, 0, 0, 0], "input": "Zero"}

    @classmethod
    def setUpClass(cls):
        cls.module = load_importer()

    @staticmethod
    def lit_material(source, destination, record):
        """A lit MetallicRoughness material under a render-state blend of the two factors, carrying ``record``."""
        equation = {"sourceFactor": source, "destinationFactor": destination, "operation": "Add", "clamp": True}
        return {"name": "specular", "alphaMode": "Blend", "unlit": False, "lightingModel": "MetallicRoughness",
                "renderState": {"blend": {"colorEquation": equation, "alphaEquation": dict(equation), "enabled": True,
                                          "display": record}}}

    def gate(self, material_entry):
        """True when a MaterialSpecularColor channel on the material is admitted, False when refused as not lit."""
        raw = {"property": "MaterialSpecularColor", "sourceDomain": "property-tracks", "node": -1,
               "target": {"kind": "MaterialSpecularColor", "index": 0, "layerIndex": -1}}
        try:
            self.module["_animation_channel_target"]({"materials": [material_entry], "nodes": []}, raw)
        except self.module["PackageError"] as refusal:
            self.assertIn("lit closure", str(refusal))
            return False
        return True

    def retired_rule(self, material_entry):
        """The gate before review fixes 2: admitted when E is a uniform source scale within [0, 1]."""
        emission, _transmission, _record = self.module["_material_blend"](material_entry)
        scale = self.module["_uniform_source_scale"](emission)
        return scale is not None and 0.0 <= min(scale[0], scale[0] + scale[1]) and max(scale[0], scale[0] + scale[1]) <= 1.0

    def test_gate_follows_the_lit_curve(self):
        """2S/ZERO (the generic lit curve with m 2) and over are admitted; SRC_ALPHA/SRC_COLOR and ZERO/INV_SRC_ALPHA
        (no lit curve: the lit surface draws the unlit color) are refused. Control: on the three non-tabulated rows the
        retired rule gives the opposite verdict, so the cases discriminate the two rules; a portable Blend alpha mode
        (no render state) still draws the lit closure and is admitted."""
        two_zero = {"family": "exact", "fit": {"kind": "exact"}, "bound": 0.0,
                    "lit": {"form": "linear", "p": 1.0, "m": 2.0, "tau": 0.0, "mAlpha": 0.0, "tauAlpha": 0.0,
                            "bound": 80.1618 / 255}}
        cases = [
            ("2S/ZERO", self.lit_material(self.TWO, NIF_FACTORS["ZERO"], two_zero), True, False),
            ("SRC_ALPHA/INV_SRC_ALPHA", self.lit_material(NIF_FACTORS["SRC_ALPHA"], NIF_FACTORS["INV_SRC_ALPHA"], OVER), True, True),
            ("SRC_ALPHA/SRC_COLOR", self.lit_material(NIF_FACTORS["SRC_ALPHA"], NIF_FACTORS["SRC_COLOR"],
                                                      RECORDS["SRC_ALPHA/SRC_COLOR"]), False, True),
            ("ZERO/INV_SRC_ALPHA", self.lit_material(NIF_FACTORS["ZERO"], NIF_FACTORS["INV_SRC_ALPHA"],
                                                     RECORDS["ZERO/INV_SRC_ALPHA"]), False, True),
        ]
        for label, entry, admitted, retired in cases:
            with self.subTest(equation=label):
                self.assertEqual(admitted, self.gate(entry))
                self.assertEqual(retired, self.retired_rule(entry))
                route = self.module["_display_blend_route"](True, self.module["_display_record"](entry["renderState"]["blend"]["display"], label))
                self.assertEqual("display-lit" if admitted else "display-lit-fallback", route)
        portable = {"name": "portable", "alphaMode": "Blend", "unlit": False, "lightingModel": "MetallicRoughness"}
        self.assertTrue(self.gate(portable))


if __name__ == "__main__":
    unittest.main()
