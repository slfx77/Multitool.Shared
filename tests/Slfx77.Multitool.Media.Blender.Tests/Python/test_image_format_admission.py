# SPDX-License-Identifier: 0BSD
"""Exercise actual native-buffer admission and loader cleanup without Blender or pixel fidelity claims."""

import math
import tempfile
import types
import unittest

from test_image_alpha_mode import _FakeImages, _FakePackage, _load_functions


class _LengthOnlyPixels:
    """A native-buffer stand-in that forbids enumeration, indexing and proportional copies."""

    def __init__(self, length):
        self.length = length

    def __len__(self):
        return self.length

    def __iter__(self):
        raise AssertionError("The guard must not copy or enumerate the pixel buffer.")

    def __getitem__(self, _index):
        raise AssertionError("The guard must not fetch pixel samples for structural admission.")


class _ConfiguredImages(_FakeImages):
    """Own real-loader fake images with independently selected dimensions and buffer lengths."""

    def __init__(self, size=(1, 1), pixels=None):
        super().__init__()
        self.size = size
        self.pixels = _LengthOnlyPixels(4) if pixels is None else pixels

    def load(self, path, check_existing=False):
        image = super().load(path, check_existing)
        image.size = self.size
        image.pixels = self.pixels
        return image


def _entry():
    """Selected EXR dimensions and original DDS dimensions remain separate declarations."""
    return {"name": "unused signed/HDR fixture", "path": "images/selected.exr", "container": "exr",
            "originalContainer": "dds", "packing": "Derivation", "byteLength": 4,
            "sha256": "ab" * 32, "colorSpace": "Non-Color",
            "descriptor": {"width": 8, "height": 4, "alphaMeaning": "Auxiliary"},
            "payloadDescriptor": {"width": 1, "height": 1, "alphaMeaning": "Auxiliary"}}


class ImageFormatAdmissionTests(unittest.TestCase):
    """Load the real guarded importer definitions; mock only Blender surfaces and package extraction."""

    def setUp(self):
        self.directory = tempfile.TemporaryDirectory()
        self.addCleanup(self.directory.cleanup)

    def _load(self, images, entry, module=None):
        bpy = types.SimpleNamespace(data=types.SimpleNamespace(images=images))
        module = _load_functions(bpy) if module is None else module
        context = types.SimpleNamespace(manifest={"images": [entry]},
                                        package=_FakePackage({entry["path"]: b"EXR!"}),
                                        directory=self.directory.name)
        context.images = module["_load_images"](context)
        return module, context

    def test_positive_selected_surface_uses_no_pixel_copy_and_keeps_unused_owner(self):
        """Original surface dimensions cannot override the selected payload; an unbound image owns its data."""
        images = _ConfiguredImages()
        _, context = self._load(images, _entry())
        image = context.images[0]
        self.assertIs(image.pixels, images.pixels)
        self.assertTrue(image.packed)
        self.assertTrue(image.use_fake_user)
        self.assertEqual("CHANNEL_PACKED", image.alpha_mode)
        self.assertEqual("Non-Color", image.colorspace_settings.name)
        self.assertEqual("Derivation", image.properties["mt_packing"])
        self.assertEqual({"width": 8, "height": 4, "alphaMeaning": "Auxiliary"},
                         image.properties["mt_descriptor"])
        self.assertEqual(1, len(images.loaded))
        self.assertEqual([], images.removed)

    def test_signed_hdr_and_negative_zero_values_are_not_modified_by_guard(self):
        """Structural admission does not remap, clamp, normalize or assert numerical equality."""
        pixels = (-2.0, 65504.0, -0.0, 1.0)
        images = _ConfiguredImages(pixels=pixels)
        _, context = self._load(images, _entry())
        self.assertIs(pixels, context.images[0].pixels)
        self.assertEqual(-1.0, math.copysign(1.0, context.images[0].pixels[2]))

    def test_standard_payload_retains_its_matching_declared_dimensions(self):
        """A lossless standard payload keeps the same known surface as its original source."""
        entry = _entry()
        entry["packing"] = "StandardPayload"
        entry["descriptor"]["width"] = 1
        entry["descriptor"]["height"] = 1
        images = _ConfiguredImages()
        _, context = self._load(images, entry)
        self.assertTrue(context.images[0].packed)
        self.assertEqual("StandardPayload", context.images[0].properties["mt_packing"])

    def test_empty_oversized_and_non_rgba_buffers_refuse_before_pack_and_remove_owner(self):
        """Equal counts alone do not qualify zero, invalid or excessive dimensions."""
        cases = [((0, 1), 0), ((1, 0), 0), ((-1, 1), 4), ((True, 1), 4), ((1.0, 1), 4),
                 ((32769, 1), 4), ((8192, 8192), 8192 * 8192 * 4), ((1, 1), 0),
                 ((1, 1), 3), ((1, 1), 5)]
        for size, length in cases:
            with self.subTest(size=size, length=length):
                images = _ConfiguredImages(size=size, pixels=_LengthOnlyPixels(length))
                module = _load_functions(types.SimpleNamespace(data=types.SimpleNamespace(images=images)))
                with self.assertRaises(module["PackageError"]):
                    self._load(images, _entry(), module)
                self.assertEqual(1, len(images.loaded))
                self.assertEqual(images.loaded, images.removed)
                self.assertFalse(images.loaded[0].packed)

    def test_selected_descriptor_mismatch_and_malformed_dimensions_refuse(self):
        """The selected payload declaration cannot silently inherit valid original dimensions."""
        for declared in (0, -1, 2, True, 1.0, "1"):
            with self.subTest(declared=declared):
                entry = _entry()
                entry["descriptor"] = {"width": 1, "height": 1}
                entry["payloadDescriptor"]["width"] = declared
                images = _ConfiguredImages()
                module = _load_functions(types.SimpleNamespace(data=types.SimpleNamespace(images=images)))
                with self.assertRaises(module["PackageError"]):
                    self._load(images, entry, module)
                self.assertEqual(images.loaded, images.removed)
                self.assertFalse(images.loaded[0].packed)

    def test_missing_or_non_object_selected_descriptor_refuses(self):
        """Explicit fallback packing requires its own descriptor object even if the original looks valid."""
        for selected in (None, [], "HALF"):
            with self.subTest(selected=selected):
                entry = _entry()
                entry["descriptor"] = {"width": 1, "height": 1}
                entry["payloadDescriptor"] = selected
                images = _ConfiguredImages()
                module = _load_functions(types.SimpleNamespace(data=types.SimpleNamespace(images=images)))
                with self.assertRaises(module["PackageError"]):
                    self._load(images, entry, module)
                self.assertEqual(images.loaded, images.removed)

    def test_empty_selected_descriptor_preserves_unknown_dimensions(self):
        """Unknown selected dimensions are not replaced by contradictory original dimensions."""
        entry = _entry()
        entry["payloadDescriptor"] = {}
        images = _ConfiguredImages()
        _, context = self._load(images, entry)
        self.assertTrue(context.images[0].packed)
        self.assertEqual({}, context.images[0].properties["mt_payload_descriptor"])

    def test_original_descriptor_applies_when_there_is_no_selected_payload(self):
        """Original packing still validates its own source dimensions."""
        entry = _entry()
        entry["packing"] = "Original"
        entry["payloadDescriptor"] = None
        images = _ConfiguredImages()
        module = _load_functions(types.SimpleNamespace(data=types.SimpleNamespace(images=images)))
        with self.assertRaises(module["PackageError"]):
            self._load(images, entry, module)
        self.assertEqual(images.loaded, images.removed)


if __name__ == "__main__":
    unittest.main()
