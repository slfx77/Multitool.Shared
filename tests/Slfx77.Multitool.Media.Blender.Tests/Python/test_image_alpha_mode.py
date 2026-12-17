# SPDX-License-Identifier: 0BSD
"""Check real importer alpha routing and image ownership without Blender or rendered-fidelity claims.

PREMUL is reserved for declared premultiplied portable base slots without a source declaration, using Blend/Additive
without an active alpha test. Explicit layers, render-state equations, disabled blending, data samples and other color
slots retain CHANNEL_PACKED. One document
image may own two datablocks sharing one extracted payload. Only Blender surfaces are mocked: the selector, blend
classifier, loaders, sample binding and native-owner lookup come from the actual importer.
"""

import ast
from importer_sources import parse_source
import os
from pathlib import Path
import struct
import tempfile
import types
import unittest

IMPORTER = Path(__file__).resolve().parents[3] / "src/Slfx77.Multitool.Media.Blender/Python/import_model.py"
MEANINGS = ("Unknown", "Opaque", "Straight", "Premultiplied", "Coverage", "Auxiliary")
FUNCTIONS = frozenset({"_construction_version",
    "PackageError", "_stream_path", "_enum", "_vec", "_optional_int", "_image_color_space", "_image_alpha_mode",
    "_load_images", "_load_image_variant", "_validate_image_buffer", "_is_native_dds_cube_strip", "_image_variant",
    "_blend_term", "_blend_component", "_compile_blend_state",
    "_sampler_settings", "_sample_binding", "_sample", "_run_chain", "_native_owners"})
CONSTANTS = frozenset({"ALPHA_MODES", "BLEND_INPUTS", "BLEND_OPERATIONS", "_BLEND_SIGNS", "WRAP_MODES",
                       "TEXTURE_FILTERS", "BLENDER_EXTENSION", "ELEMENT_KINDS", "LAYER_ROLES", "ROLE_CHAIN", "COLOR_ROLES"})


def _load_functions(fake_bpy):
    """Compile selected real definitions, including enum parsing and the structural blend classifier."""
    parsed = parse_source(IMPORTER)
    selected, found = [], set()
    for node in parsed.body:
        if isinstance(node, (ast.FunctionDef, ast.ClassDef)) and node.name in FUNCTIONS:
            selected.append(node)
            found.add(node.name)
        elif isinstance(node, ast.Assign):
            names = {target.id for target in node.targets if isinstance(target, ast.Name)} & CONSTANTS
            if names:
                selected.append(node)
                found.update(names)
    missing = (FUNCTIONS | CONSTANTS) - found
    if missing:
        raise AssertionError("Missing importer definitions: %s." % sorted(missing))

    def set_prop(owner, name, value):
        """Retain properties on fake images and shader nodes."""
        if value is not None:
            owner.properties[name] = value

    def wrap_group(image, wrap_u, wrap_v, nearest):
        """Record the actual datablock selected for a mixed-wrap sampler."""
        return types.SimpleNamespace(image=image, wrap_u=wrap_u, wrap_v=wrap_v, nearest=nearest)

    def srgb(graph, rgb, encode):
        """Record role-domain conversion without simulating Blender's color arithmetic."""
        graph.conversions.append((rgb, encode))
        return ("srgb", rgb, encode)

    namespace = {"os": os, "struct": struct, "bpy": fake_bpy, "_set_prop": set_prop, "_wrap_sampler_group": wrap_group,
                 "_uv_socket": lambda *_args: object(), "_srgb": srgb}
    exec(compile(ast.Module(body=selected, type_ignores=[]), str(IMPORTER), "exec"), namespace)
    return namespace


class _FakeImage:
    """Image members used by the loader, initially in Blender's STRAIGHT mode."""

    def __init__(self, path):
        """Create one privately owned image."""
        self.path = path
        self.name = os.path.basename(path)
        self.colorspace_settings = types.SimpleNamespace(name="sRGB")
        self.alpha_mode = "STRAIGHT"
        self.filepath_raw = path
        self.packed = False
        self.properties = {}
        self.size = (1, 1)
        self.channels = 4
        self.pixels = (0.0, 0.0, 0.0, 1.0)

    def pack(self):
        """Record ownership of encoded image bytes."""
        self.packed = True


class _FakeImages:
    """Record image loads without decoding payloads."""

    def __init__(self):
        """Initialize the load record."""
        self.loaded = []
        self.removed = []

    def load(self, path, check_existing=False):
        """Create a fresh object and reject path-based datablock aliasing."""
        if check_existing:
            raise AssertionError("Document identities and alpha modes must not alias by file path.")
        image = _FakeImage(path)
        self.loaded.append(image)
        return image

    def remove(self, image, do_unlink=False):
        """Record cleanup only for the privately loaded image owned by this fixture."""
        if image not in self.loaded or not do_unlink:
            raise AssertionError("Image failure cleanup must unlink its owned datablock.")
        self.removed.append(image)


class _FakePackage:
    """Extract tiny package members and count extractions."""

    def __init__(self, members):
        """Borrow the test payload dictionary."""
        self.members = members
        self.extractions = []

    def extract(self, member, directory):
        """Write the requested member beneath the temporary directory."""
        self.extractions.append(member)
        path = os.path.join(directory, *member.split("/"))
        os.makedirs(os.path.dirname(path), exist_ok=True)
        with open(path, "wb") as handle:
            handle.write(self.members[member])
        return path


class _FakeGraph:
    """Minimal node surface for the real sample-binding function."""

    def __init__(self, material):
        """Attach the material whose route controls sampling."""
        self.material_entry = material
        self.nodes, self.links, self.conversions = [], [], []

    def node(self, kind, name):
        """Create sockets and retain importer image/group assignments."""
        node = types.SimpleNamespace(kind=kind, name=name, properties={}, image=None, node_tree=None,
                                     inputs={"Vector": object()}, outputs={"Color": object(), "Alpha": object()})
        self.nodes.append(node)
        return node

    def link(self, source, destination):
        """Record a shader connection."""
        self.links.append((source, destination))


def _entry(name="texture", path="images/shared.dds", color_space="sRGB", meaning="Premultiplied", payload_meaning=None):
    """Construct independently declared source and payload alpha meanings."""
    entry = {"name": name, "path": path, "container": "dds", "sha256": "AB" * 32,
             "byteLength": 4, "colorSpace": color_space}
    if meaning is not None:
        entry["descriptor"] = {"alphaMeaning": meaning}
    if payload_meaning is not None:
        entry["payloadDescriptor"] = {"alphaMeaning": payload_meaning}
    return entry


def _blend(operation="Add", source="SourceAlpha", enabled=True):
    """Construct equations for the real structural classifier."""
    equation = {"operation": operation, "sourceFactor": {"input": source, "scale": [1, 1, 1, 1]},
                "destinationFactor": {"input": "SourceAlpha", "constant": [1, 1, 1, 1], "scale": [-1, -1, -1, -1]}}
    return {"enabled": enabled, "colorEquation": equation, "alphaEquation": equation}


class _ImageTestCase(unittest.TestCase):
    """Own temporary inputs and mock Blender surfaces."""

    def setUp(self):
        """Load the importer functions without importing bpy."""
        self.directory = tempfile.TemporaryDirectory()
        self.addCleanup(self.directory.cleanup)
        self.images = _FakeImages()
        self.scene = object()
        self.bpy = types.SimpleNamespace(data=types.SimpleNamespace(images=self.images),
                                         context=types.SimpleNamespace(scene=self.scene))
        self.module = _load_functions(self.bpy)
        self.rule = self.module["_image_alpha_mode"]

    def load_context(self, entries, samplers=None):
        """Keep prepared payloads alive for lazy variants after canonical loading."""
        members = {entry["path"]: b"DDS " for entry in entries if entry.get("path")}
        ctx = types.SimpleNamespace(manifest={"images": entries, "samplers": samplers or [{}]},
                                    package=_FakePackage(members), directory=self.directory.name, missing=[])
        ctx.images = self.module["_load_images"](ctx)
        return ctx


class ImageBufferTests(_ImageTestCase):
    """A whole DDS cube can load as a strip without weakening ordinary image checks."""

    def validate_cube(self, *, cube=True, caps=0xFE00, width=4, height=24, array_size=None,
                      container="dds", declared_face_size=4):
        header = bytearray(128 if array_size is None else 148)
        header[:4] = b"DDS "
        struct.pack_into("<I", header, 4, 124)
        struct.pack_into("<II", header, 12, 4, 4)
        header[84:88] = b"DXT1" if array_size is None else b"DX10"
        struct.pack_into("<I", header, 112, caps)
        if array_size is not None:
            struct.pack_into("<III", header, 132, 3, 4, array_size)
        path = Path(self.directory.name) / "cube.dds"
        path.write_bytes(header)
        image = types.SimpleNamespace(size=(width, height), pixels=[0] * (width * height * 4))
        descriptor = {"width": 4, "height": declared_face_size, "isCube": cube}
        entry = {"container": container, "descriptor": descriptor, "packing": "Original"}
        self.module["_validate_image_buffer"](image, entry, 0, path)

    def test_complete_cube_strip_matches_one_face_descriptor(self):
        self.validate_cube()
        self.validate_cube(array_size=1)

    def test_unrelated_shapes_and_cube_arrays_remain_rejected(self):
        for case in ({"cube": False}, {"caps": 0x7E00}, {"width": 5}, {"height": 20},
                     {"container": "png"}, {"declared_face_size": 5}, {"array_size": 2}):
            with self.subTest(case=case), self.assertRaisesRegex(self.module["PackageError"], "selected descriptor"):
                self.validate_cube(**case)


class ImageAlphaModeRuleTests(_ImageTestCase):
    """Bind interpretation to material route, alpha declaration and color role."""

    def test_every_alpha_meaning_and_color_space(self):
        """Only premultiplied color base samples on Blend/Additive use PREMUL."""
        for space in ("sRGB", "Mixed", "Non-Color"):
            for meaning in MEANINGS + (None,):
                for mode in ("Opaque", "Mask", "Blend", "Additive"):
                    with self.subTest(space=space, meaning=meaning, mode=mode):
                        expected = ("PREMUL" if meaning == "Premultiplied" and space != "Non-Color"
                                    and mode in ("Blend", "Additive") else "CHANNEL_PACKED")
                        self.assertEqual(expected, self.rule(_entry(color_space=space, meaning=meaning),
                                                             {"alphaMode": mode}, portable_base=True))

    def test_enum_case_and_payload_precedence(self):
        """Case-insensitive payload declarations describe the bytes actually loaded."""
        for spelling in ("premultiplied", "PREMULTIPLIED", "PreMultiplied"):
            with self.subTest(spelling=spelling):
                self.assertEqual("PREMUL", self.rule(_entry(color_space="sRgB", meaning=spelling),
                                                    {"alphaMode": "bLeNd"}, True))
        self.assertEqual("CHANNEL_PACKED", self.rule(_entry(payload_meaning="Straight"), {"alphaMode": "Blend"}, True))
        self.assertEqual("PREMUL", self.rule(_entry(meaning="Straight", payload_meaning="Premultiplied"),
                                            {"alphaMode": "Additive"}, True))
        entry = _entry()
        entry.pop("colorSpace")
        entry["payloadDescriptor"] = {"alphaMeaning": "Premultiplied", "colorSpace": "Linear"}
        self.assertEqual("CHANNEL_PACKED", self.rule(entry, {"alphaMode": "Blend"}, True))

    def test_non_base_and_unbound_samples_keep_stored_texels(self):
        """A descriptor alone never changes unbound or non-base color inputs."""
        self.assertEqual("CHANNEL_PACKED", self.rule(_entry()))
        self.assertEqual("CHANNEL_PACKED", self.rule(_entry(), {"alphaMode": "Blend"}))
        self.assertEqual("CHANNEL_PACKED", self.rule(_entry(), None, True))

    def test_actual_blend_classification_controls_route(self):
        """Affine equations and disabled blending stay packed; actual fallback routes use portable interpretation."""
        cases = (("Add", "SourceAlpha", True, "Affine", "CHANNEL_PACKED"),
                 ("Max", "SourceAlpha", True, "NonAffine", "PREMUL"),
                 ("Add", "DestinationAlpha", True, "DestinationAlpha", "PREMUL"),
                 ("Max", "SourceAlpha", False, "NonAffine", "CHANNEL_PACKED"))
        for operation, source, enabled, classification, expected in cases:
            for mode in ("Blend", "Additive"):
                with self.subTest(operation=operation, source=source, enabled=enabled, mode=mode):
                    blend = _blend(operation, source, enabled)
                    self.assertEqual(classification, self.module["_compile_blend_state"](blend)[0])
                    material = {"alphaMode": mode, "renderState": {"blend": blend}}
                    self.assertEqual(expected, self.rule(_entry(), material, True))

    def test_alpha_test_precedes_portable_blending(self):
        """Enabled alpha tests, including their default, read the packed interpretation."""
        for alpha_test, expected in (({}, "CHANNEL_PACKED"), ({"enabled": True}, "CHANNEL_PACKED"),
                                     ({"enabled": False}, "PREMUL")):
            for mode in ("Blend", "Additive"):
                with self.subTest(alpha_test=alpha_test, mode=mode):
                    self.assertEqual(expected, self.rule(_entry(),
                        {"alphaMode": mode, "renderState": {"alphaTest": alpha_test}}, True))

    def test_invalid_route_declarations_are_rejected(self):
        """Malformed eligible color spaces, alpha modes and blend equations retain explicit errors."""
        for entry, material in ((_entry(color_space="invalid"), {"alphaMode": "Blend"}),
                                (_entry(), {"alphaMode": "invalid"}),
                                (_entry(), {"alphaMode": "Blend", "renderState": {"blend": _blend("invalid")}})):
            with self.subTest(entry=entry, material=material):
                with self.assertRaises(self.module["PackageError"]):
                    self.rule(entry, material, True)


class LoadImagesAlphaModeTests(_ImageTestCase):
    """Check canonical loading, lazy identities, metadata and malformed input."""

    def test_canonical_images_are_packed_and_missing_images_stay_absent(self):
        """Canonical images never select a material interpretation prematurely."""
        declarations = [(space, meaning) for space in ("sRGB", "Mixed", "Non-Color") for meaning in MEANINGS]
        entries = [_entry(str(index), "images/%d.dds" % index, space, meaning)
                   for index, (space, meaning) in enumerate(declarations)]
        entries.append({"name": "missing", "missing": "absent from source"})
        ctx = self.load_context(entries)
        self.assertIsNone(ctx.images[-1])
        self.assertEqual(len(entries) - 1, len(self.images.loaded))
        for index, image in enumerate(ctx.images[:-1]):
            with self.subTest(index=index):
                self.assertEqual("CHANNEL_PACKED", image.alpha_mode)
                self.assertTrue(image.packed)
                self.assertEqual(entries[index]["name"], image.name)
                expected_space = "Non-Color" if entries[index]["colorSpace"] == "Non-Color" else "sRGB"
                self.assertEqual(expected_space, image.colorspace_settings.name)
                self.assertIs(image, ctx.image_variants[index, "CHANNEL_PACKED"])
        self.assertIsNone(self.module["_image_variant"](ctx, len(entries) - 1, "PREMUL"))
        self.assertEqual([self.scene], self.module["_native_owners"](ctx, {"kind": "Image", "index": len(entries) - 1}))

    def test_variants_share_payload_and_preserve_source_metadata(self):
        """Two cached interpretations extract once and retain their source properties."""
        entry = _entry(payload_meaning="Premultiplied")
        entry.update({"origin": {"archive": "assets.ba2"}, "location": {"entry": "same.dds"},
                      "packing": "standardPayload", "standardPayloadNote": "preserved bytes", "extras": {"tag": 7}})
        ctx = self.load_context([entry])
        packed = ctx.images[0]
        premul = self.module["_image_variant"](ctx, 0, "PREMUL")
        self.assertIsNot(packed, premul)
        self.assertIs(premul, self.module["_image_variant"](ctx, 0, "PREMUL"))
        self.assertIs(packed, self.module["_image_variant"](ctx, 0, "CHANNEL_PACKED"))
        self.assertEqual(2, len(self.images.loaded))
        self.assertEqual([entry["path"]], ctx.package.extractions)
        for image in (packed, premul):
            self.assertTrue(image.packed)
            self.assertEqual("//mt_images/shared.dds", image.filepath_raw)
            self.assertEqual("texture", image.properties["mt_name"])
            self.assertEqual(0, image.properties["mt_image_index"])
            self.assertEqual("ab" * 32, image.properties["mt_sha256"])
            self.assertEqual("dds", image.properties["mt_source_container"])
            self.assertEqual(image.alpha_mode, image.properties["mt_alpha_mode"])
            for field, prop in (("descriptor", "mt_descriptor"), ("payloadDescriptor", "mt_payload_descriptor"),
                                ("origin", "mt_origin"), ("location", "mt_source_location"),
                                ("packing", "mt_packing"), ("standardPayloadNote", "mt_standard_payload_note"),
                                ("extras", "mt_extras")):
                self.assertEqual(entry[field], image.properties[prop])
        self.assertEqual("CHANNEL_PACKED", packed.alpha_mode)
        self.assertEqual("PREMUL", premul.alpha_mode)
        self.assertEqual([packed, premul], self.module["_native_owners"](ctx, {"kind": "Image", "index": 0}))

    def test_duplicate_document_images_do_not_alias_by_payload_or_name(self):
        """Equal labels and payload paths preserve each document identity in both modes."""
        ctx = self.load_context([_entry(), _entry()])
        variants = [self.module["_image_variant"](ctx, index, mode)
                    for index in range(2) for mode in ("CHANNEL_PACKED", "PREMUL")]
        self.assertEqual(4, len({id(image) for image in variants}))
        self.assertEqual([0, 0, 1, 1], [image.properties["mt_image_index"] for image in variants])
        self.assertEqual(["images/shared.dds"], ctx.package.extractions)
        for index in range(2):
            self.assertEqual(variants[index * 2:index * 2 + 2],
                             self.module["_native_owners"](ctx, {"kind": "Image", "index": index}))

    def test_invalid_inputs_fail_before_datablock_creation(self):
        """Missing/unsafe paths and false byte-length declarations cannot reach the image loader."""
        for entry in ({"name": "no source"}, _entry(path="../outside.dds"), _entry(path="/root.dds"),
                      _entry(path="images\\bad.dds"), dict(_entry(), byteLength=5)):
            with self.subTest(entry=entry):
                with self.assertRaises(self.module["PackageError"]):
                    self.load_context([entry])
                self.assertEqual([], self.images.loaded)

    def test_unsupported_variant_is_rejected(self):
        """STRAIGHT cannot be requested as a third interpretation."""
        ctx = self.load_context([_entry()])
        with self.assertRaises(self.module["PackageError"]):
            self.module["_image_variant"](ctx, 0, "STRAIGHT")
        self.assertEqual(1, len(self.images.loaded))


class ImageSampleBindingTests(_ImageTestCase):
    """Direct texture nodes and mixed-wrap groups receive the route-selected variant."""

    def test_direct_and_mixed_wrap_samples_use_selected_variant(self):
        """One image serves base, render-state, emissive and data paths without mode mutation."""
        ctx = self.load_context([_entry()], [{"wrapU": "Repeat", "wrapV": "Repeat"},
                                            {"wrapU": "Repeat", "wrapV": "ClampToEdge", "magFilter": "Nearest"}])
        routes = (({"alphaMode": "Blend"}, True, True, "PREMUL"),
                  ({"alphaMode": "Additive"}, True, True, "PREMUL"),
                  ({"alphaMode": "Blend", "renderState": {"blend": _blend()}}, True, True, "CHANNEL_PACKED"),
                  ({"alphaMode": "Blend", "renderState": {"alphaTest": {}}}, True, True, "CHANNEL_PACKED"),
                  ({"alphaMode": "Blend"}, True, False, "CHANNEL_PACKED"),
                  ({"alphaMode": "Blend"}, False, True, "CHANNEL_PACKED"))
        for sampler in range(2):
            for material, want_color, portable_base, expected in routes:
                with self.subTest(sampler=sampler, material=material, color=want_color, base=portable_base):
                    graph = _FakeGraph(material)
                    sampled = self.module["_sample"](graph, ctx, {"image": 0, "sampler": sampler}, want_color,
                                                     portable_base=portable_base)
                    node = graph.nodes[-1]
                    selected = node.image if sampler == 0 else node.node_tree.image
                    self.assertIs(ctx.image_variants[0, expected], selected)
                    self.assertEqual(expected, selected.alpha_mode)
                    self.assertEqual("ShaderNodeTexImage" if sampler == 0 else "ShaderNodeGroup", node.kind)
                    self.assertIs(sampled[1], node.outputs["Alpha"])
                    self.assertEqual(1, len(graph.links))
                    self.assertEqual(0 if want_color else 1, len(graph.conversions))
        self.assertEqual(2, len(self.images.loaded))
        self.assertEqual(["images/shared.dds"], ctx.package.extractions)
        self.assertEqual("CHANNEL_PACKED", ctx.images[0].alpha_mode)

    def test_noncolor_base_remains_packed_and_converts_color_domain(self):
        """A NonColor image used as a color base retains the packed interpretation."""
        ctx = self.load_context([_entry(color_space="Non-Color")])
        graph = _FakeGraph({"alphaMode": "Blend"})
        self.module["_sample"](graph, ctx, {"image": 0, "sampler": 0}, True, portable_base=True)
        self.assertIs(ctx.images[0], graph.nodes[0].image)
        self.assertEqual([(graph.nodes[0].outputs["Color"], False)], graph.conversions)
        self.assertEqual(1, len(self.images.loaded))

    def test_explicit_base_layers_keep_packed_samples_in_portable_blends(self):
        """Even default modulation layers retain stored texels because the complete source program owns their alpha."""
        entry = _entry()
        ctx = self.load_context([entry])
        layers = [{"role": role, "binding": {"image": 0, "sampler": 0}} for role in ("BaseColor", "Detail")]
        applied = []

        def apply_layer(_graph, layer, sample_rgb, sample_alpha, _rgb, _alpha):
            """Record layer inputs without replacing the real chain's sampling or interpretation selection."""
            applied.append((layer, sample_rgb, sample_alpha))
            return sample_rgb, sample_alpha

        self.module["_apply_layer"] = apply_layer
        for mode in ("Blend", "Additive"):
            with self.subTest(mode=mode):
                material = {"alphaMode": mode, "source": {"layers": layers}}
                self.assertEqual("CHANNEL_PACKED", self.rule(entry, material, portable_base=True))
                self.assertEqual("CHANNEL_PACKED", self.rule(entry, {"alphaMode": mode, "source": {}}, True))
                graph = _FakeGraph(material)
                applied.clear()
                rgb, alpha, count = self.module["_run_chain"](graph, ctx, layers, "base", (1, 1, 1), 1)
                self.assertEqual(2, count)
                self.assertEqual(2, len(applied))
                self.assertEqual(2, len(graph.nodes))
                for node in graph.nodes:
                    self.assertIs(ctx.images[0], node.image)
                    self.assertEqual("CHANNEL_PACKED", node.image.alpha_mode)
                self.assertIs(graph.nodes[-1].outputs["Color"], rgb)
                self.assertIs(graph.nodes[-1].outputs["Alpha"], alpha)
        self.assertEqual({(0, "CHANNEL_PACKED")}, set(ctx.image_variants))
        self.assertEqual(1, len(self.images.loaded))

    def test_missing_and_invalid_binding_identities(self):
        """Missing images produce no node; absent image and sampler identities fail explicitly."""
        ctx = self.load_context([_entry(), {"name": "missing", "missing": "not found"}])
        graph = _FakeGraph({"alphaMode": "Blend"})
        self.assertIsNone(self.module["_sample"](graph, ctx, {"image": 1, "sampler": 0}, True, portable_base=True))
        self.assertEqual([1], ctx.missing)
        self.assertEqual([], graph.nodes)
        for binding in ({"image": -1, "sampler": 0}, {"image": 2, "sampler": 0}, {"image": 0, "sampler": 9}):
            with self.subTest(binding=binding):
                with self.assertRaises(self.module["PackageError"]):
                    self.module["_sample"](graph, ctx, binding, True, portable_base=True)


if __name__ == "__main__":
    unittest.main()
