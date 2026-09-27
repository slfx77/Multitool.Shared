# SPDX-License-Identifier: 0BSD
"""Exercise the importer's actual image alpha-mode rule and image loader without importing Blender or rendering.

Blender's default alpha mode STRAIGHT hands a texture node's Color output premultiplied whenever its Alpha output is not
linked (Cycles associates the 8-bit texel as floor(c * a / 255), measured on the 2026-09-25 hop F render). The source
samples the stored texel as is, and for an image not declared premultiplied that texel is straight color, so such an
image must load CHANNEL_PACKED and a declared premultiplied image PREMUL, for color and Non-Color images alike.

LoadImagesAlphaModeTests is the test that discriminates against the importer this change replaced: it runs that
importer's own _load_images (which it loads without _image_alpha_mode) and fails on the assigned modes. The rule tests
fail there only because _image_alpha_mode is absent.
"""

import ast
import os
from pathlib import Path
import tempfile
import types
import unittest

IMPORTER = Path(__file__).resolve().parents[3] / "src/Slfx77.Multitool.Media.Blender/Python/import_model.py"
BLENDER_DEFAULT_ALPHA_MODE = "STRAIGHT"
MEANINGS = ("Unknown", "Opaque", "Straight", "Premultiplied", "Coverage", "Auxiliary")  # SceneAlphaMeaning members
IMAGE_LOADING = frozenset({"PackageError", "_stream_path", "_image_color_space", "_load_images"})
ALPHA_RULE = "_image_alpha_mode"


def _load_functions(fake_bpy=None, required=IMAGE_LOADING | {ALPHA_RULE}, optional=frozenset()):
    """Load the named importer definitions; ``bpy`` is the given fake, ``_set_prop`` records into the image.

    Every ``required`` definition must exist. An ``optional`` one is loaded when present, so the loader test runs the
    importer's own ``_load_images`` even at a revision without ``_image_alpha_mode`` and fails there on the modes it
    assigns, not on a missing name.
    """
    parsed = ast.parse(IMPORTER.read_text(encoding="utf-8-sig"), filename=str(IMPORTER))
    wanted = set(required) | set(optional)
    selected = [node for node in parsed.body if isinstance(node, (ast.FunctionDef, ast.ClassDef)) and node.name in wanted]
    missing = set(required) - {node.name for node in selected}
    if missing:
        raise AssertionError("The importer no longer exposes the expected image loading functions: %s." % sorted(missing))
    namespace = {"os": os, "bpy": fake_bpy,
                 "_set_prop": lambda owner, name, value: None if value is None else owner.properties.__setitem__(name, value)}
    exec(compile(ast.Module(body=selected, type_ignores=[]), str(IMPORTER), "exec"), namespace)
    return namespace


def _legacy_alpha_mode(entry, color_space):
    """The rule this change replaces (import_model.py at 48d744a, lines 779-783), restated only as a control."""
    descriptor = entry.get("payloadDescriptor") or entry.get("descriptor") or {}
    if color_space == "Non-Color":
        return "CHANNEL_PACKED"
    if str(descriptor.get("alphaMeaning") or "").lower() == "premultiplied":
        return "PREMUL"
    return BLENDER_DEFAULT_ALPHA_MODE


class _FakeImage:
    """The bpy.types.Image members _load_images touches; alpha_mode starts at Blender's default."""

    def __init__(self, path):
        self.path = path
        self.name = os.path.basename(path)
        self.colorspace_settings = types.SimpleNamespace(name="sRGB")
        self.alpha_mode = BLENDER_DEFAULT_ALPHA_MODE
        self.filepath_raw = path
        self.packed = False
        self.properties = {}

    def pack(self):
        """Record that the image was packed."""
        self.packed = True


class _FakeImages:
    """bpy.data.images.load only."""

    def __init__(self):
        self.loaded = []

    def load(self, path, check_existing=False):
        """Return a new fake image per call, as check_existing=False does."""
        image = _FakeImage(path)
        self.loaded.append(image)
        return image


class _FakePackage:
    """ctx.package.extract: writes the named member's bytes to the directory and returns the path."""

    def __init__(self, members):
        self.members = members

    def extract(self, member, directory):
        """Write one member below ``directory``."""
        path = os.path.join(directory, *member.split("/"))
        os.makedirs(os.path.dirname(path), exist_ok=True)
        with open(path, "wb") as handle:
            handle.write(self.members[member])
        return path


def _entry(name, path, color_space, meaning=None, payload_meaning=None):
    """A manifest image entry with an optional source and payload alpha meaning."""
    entry = {"name": name, "path": path, "container": "dds", "sha256": "0" * 64, "byteLength": 4, "colorSpace": color_space}
    if meaning is not None:
        entry["descriptor"] = {"alphaMeaning": meaning}
    if payload_meaning is not None:
        entry["payloadDescriptor"] = {"alphaMeaning": payload_meaning}
    return entry


class ImageAlphaModeRuleTests(unittest.TestCase):
    """The pure rule: PREMUL only for declared premultiplied alpha, CHANNEL_PACKED for everything else."""

    def setUp(self):
        """Load the rule without a Blender surface."""
        self.rule = _load_functions()["_image_alpha_mode"]

    def test_every_alpha_meaning(self):
        """Every SceneAlphaMeaning member plus an absent meaning; only Premultiplied selects PREMUL.

        The rule reads no color space. The sRGB and Non-Color cases are a regression guard against a future color-space
        dependence (the replaced rule forced Non-Color images to CHANNEL_PACKED whatever they declared)."""
        for color_space in ("sRGB", "Non-Color"):
            for meaning in MEANINGS + (None,):
                entry = {"colorSpace": color_space}
                if meaning is not None:
                    entry["descriptor"] = {"alphaMeaning": meaning}
                with self.subTest(colorSpace=color_space, alphaMeaning=meaning):
                    self.assertEqual("PREMUL" if meaning == "Premultiplied" else "CHANNEL_PACKED", self.rule(entry))

    def test_meaning_matches_case_insensitively(self):
        """Enum names match case-insensitively, like every other manifest enum the importer reads."""
        for spelling in ("premultiplied", "PREMULTIPLIED", "PreMultiplied"):
            with self.subTest(spelling=spelling):
                self.assertEqual("PREMUL", self.rule({"descriptor": {"alphaMeaning": spelling}}))

    def test_payload_descriptor_takes_precedence(self):
        """The payload descriptor describes the bytes Blender loads, so it wins over the source descriptor both ways."""
        self.assertEqual("CHANNEL_PACKED", self.rule({"descriptor": {"alphaMeaning": "Premultiplied"},
                                                      "payloadDescriptor": {"alphaMeaning": "Straight"}}))
        self.assertEqual("PREMUL", self.rule({"descriptor": {"alphaMeaning": "Straight"},
                                              "payloadDescriptor": {"alphaMeaning": "Premultiplied"}}))

    def test_blender_default_is_never_chosen(self):
        """Control: STRAIGHT (the mode that premultiplies an unlinked Color output) is never the rule's answer."""
        answers = {self.rule({"descriptor": {"alphaMeaning": meaning}}) for meaning in MEANINGS}
        self.assertEqual({"PREMUL", "CHANNEL_PACKED"}, answers)
        self.assertNotIn(BLENDER_DEFAULT_ALPHA_MODE, answers)


class LoadImagesAlphaModeTests(unittest.TestCase):
    """The actual image loader assigns the rule's mode to every loaded image, independently per document image."""

    CASES = (  # (entry, expected Blender color space, expected alpha mode)
        (_entry("srgb_unknown", "images/a.dds", "sRGB", "Unknown"), "sRGB", "CHANNEL_PACKED"),
        (_entry("srgb_straight", "images/b.dds", "sRGB", "Straight"), "sRGB", "CHANNEL_PACKED"),
        (_entry("mixed_auxiliary", "images/c.dds", "Mixed", "Auxiliary"), "sRGB", "CHANNEL_PACKED"),
        (_entry("noncolor_unknown", "images/d.dds", "Non-Color", "Unknown"), "Non-Color", "CHANNEL_PACKED"),
        (_entry("srgb_premultiplied", "images/e.dds", "sRGB", "Premultiplied"), "sRGB", "PREMUL"),
        (_entry("noncolor_premultiplied", "images/f.dds", "Non-Color", "Premultiplied"), "Non-Color", "PREMUL"),
        # two document images sharing one payload: each keeps its own declared meaning
        (_entry("shared_straight", "images/g.dds", "sRGB", "Premultiplied", payload_meaning="Straight"), "sRGB", "CHANNEL_PACKED"),
        (_entry("shared_premultiplied", "images/g.dds", "sRGB", "Straight", payload_meaning="Premultiplied"), "sRGB", "PREMUL"),
    )

    def _load(self):
        """Run the actual _load_images over CASES plus one missing image; returns (images, fake bpy images)."""
        images = _FakeImages()
        bpy = types.SimpleNamespace(data=types.SimpleNamespace(images=images))
        module = _load_functions(bpy, required=IMAGE_LOADING, optional={ALPHA_RULE})
        manifest = {"images": [dict(entry) for entry, _space, _mode in self.CASES]
                    + [{"name": "missing", "missing": "not in the source", "colorSpace": "sRGB"}]}
        members = {entry["path"]: b"DDS " for entry, _space, _mode in self.CASES}
        with tempfile.TemporaryDirectory() as directory:
            ctx = types.SimpleNamespace(manifest=manifest, package=_FakePackage(members), directory=directory)
            loaded = module["_load_images"](ctx)
        return loaded, images

    def test_every_loaded_image_takes_the_rule(self):
        """Each image's alpha mode and color space equal the expected table; the missing image yields None."""
        loaded, images = self._load()
        self.assertEqual(len(self.CASES) + 1, len(loaded))
        self.assertIsNone(loaded[-1])
        self.assertEqual(len(self.CASES), len(images.loaded))
        for (entry, space, mode), image in zip(self.CASES, loaded):
            with self.subTest(image=entry["name"]):
                self.assertEqual(mode, image.alpha_mode)
                self.assertEqual(space, image.colorspace_settings.name)
                self.assertTrue(image.packed)
                self.assertEqual(entry["name"], image.name)

    def test_fixture_discriminates_the_replaced_rule(self):
        """Control: the replaced rule answers differently on this fixture (it left sRGB images STRAIGHT and forced
        Non-Color premultiplied images to CHANNEL_PACKED), so the loader test above, which runs whatever _load_images
        the importer holds, fails on those images against the importer before this change."""
        differing = [entry["name"] for entry, space, mode in self.CASES if _legacy_alpha_mode(entry, space) != mode]
        self.assertIn("srgb_unknown", differing)
        self.assertIn("noncolor_premultiplied", differing)
        self.assertGreaterEqual(len(differing), 5)
        agreeing = [entry["name"] for entry, space, mode in self.CASES if _legacy_alpha_mode(entry, space) == mode]
        self.assertIn("srgb_premultiplied", agreeing)  # the declared-premultiplied color case keeps PREMUL


if __name__ == "__main__":
    unittest.main()
