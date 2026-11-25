# SPDX-License-Identifier: 0BSD
"""Exercise the Blender API probe with class-level RNA doubles, without starting Blender."""

import importlib
import importlib.util
from pathlib import Path
import re
import sys
from types import SimpleNamespace
import unittest
from unittest.mock import patch

import numpy as np

from runtime_api_fakes import fake_bpy


PYTHON = Path(__file__).resolve().parents[3] / "src/Slfx77.Multitool.Media.Blender/Python"
ENTRY = re.compile(r"[A-Z][A-Za-z0-9]*(\.[a-z][a-z0-9_]*(=[A-Z][A-Z0-9_]*|\(\))?)?")
ROUTES = {"ordinary", "reflectedFaces", "matrixControllers", "directActions", "normalTransport",
          "armaturePreparation", "savedPoseSampler"}


def _fresh_package():
    """Forget any cached importer package so each load reads the sources beside this test tree."""
    for name in [name for name in sys.modules if name == "blender_import" or name.startswith("blender_import.")]:
        del sys.modules[name]


def _modules():
    """Import the real probe and contract beside the importer; neither needs bpy, and no bytecode is written."""
    with patch.object(sys, "path", [str(PYTHON)] + sys.path), patch.dict(sys.modules), \
            patch.object(sys, "dont_write_bytecode", True):
        _fresh_package()
        return (importlib.import_module("blender_import.runtime_api"),
                importlib.import_module("blender_import.contract"))


PROBE, CONTRACT = _modules()


def _transport(bpy):
    """Load the real normal-transport installer over one bpy double, as the importer loads it beside itself."""
    with patch.object(sys, "path", [str(PYTHON)] + sys.path), patch.dict(sys.modules, {"bpy": bpy}), \
            patch.object(sys, "dont_write_bytecode", True):
        _fresh_package()
        spec = importlib.util.spec_from_file_location("_tested_skin_normals", PYTHON / "skin_normals.py")
        module = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(module)
    return module


def _install(module):
    """Reach the installer's first object check; a non-mesh object is refused only after the probe passes."""
    joints = np.zeros((1, 1), dtype="<i4")
    weights = np.ones((1, 1), dtype="<f4")
    module.install(SimpleNamespace(type="EMPTY"), SimpleNamespace(type="ARMATURE"), ["bone"], joints, weights)


class RuntimeApiProbeTests(unittest.TestCase):
    """Any Blender at or above 5.0 passes unless a route's listed API is missing; the refusal names it."""

    def test_routes_and_spellings_are_the_documented_ones(self):
        """Every entry names a type, a property, an enum item or a function; the floor is the package contract's."""
        self.assertEqual(ROUTES, set(PROBE.RUNTIME_API_ROUTES))
        for route, entries in PROBE.RUNTIME_API_ROUTES.items():
            self.assertEqual(len(entries), len(set(entries)), route)
            for entry in entries:
                with self.subTest(route=route, entry=entry):
                    self.assertIsNotNone(ENTRY.fullmatch(entry))
        self.assertEqual((5, 0, 0), PROBE.MINIMUM_BLENDER)
        self.assertIs(CONTRACT.MINIMUM_BLENDER, PROBE.MINIMUM_BLENDER)

    def test_a_complete_blender_passes_every_route_at_any_supported_version(self):
        """5.0.0, the measured 5.1.1 build and 5.3.0 with the API present are all accepted and identified."""
        for version, build, text in [((5, 0, 0), b"", "unknown"), ((5, 1, 1), b"b70da489d7f4", "b70da489d7f4"),
                                     ((5, 3, 0), b"02f0899d78e3", "02f0899d78e3"), ((6, 0, 2), "abc123", "abc123")]:
            with self.subTest(version=version):
                bpy = fake_bpy(PROBE.RUNTIME_API_ROUTES, version, build)
                self.assertEqual([], PROBE._runtime_api_missing(bpy, tuple(PROBE.RUNTIME_API_ROUTES)))
                identity = PROBE._runtime_api_require(bpy, tuple(PROBE.RUNTIME_API_ROUTES), ValueError)
                self.assertEqual((version, ".".join(map(str, version)), text), identity)

    def test_each_missing_entry_is_refused_by_name_before_scene_data(self):
        """Removing any one listed API refuses the routes that list it, naming the entry, and no other route."""
        prefix = "Blender 5.3.0 (build 02f0899d78e3) lacks the Blender API this export uses: "
        suffix = ". No scene data has been created."
        for route, entries in PROBE.RUNTIME_API_ROUTES.items():
            for entry in entries:
                with self.subTest(route=route, entry=entry):
                    bpy = fake_bpy(PROBE.RUNTIME_API_ROUTES, (5, 3, 0), b"02f0899d78e3", missing=(entry,))
                    with self.assertRaises(ValueError) as raised:
                        PROBE._runtime_api_require(bpy, (route,), ValueError)
                    message = str(raised.exception)
                    self.assertTrue(message.startswith(prefix) and message.endswith(suffix), message)
                    self.assertEqual([entry], message[len(prefix):-len(suffix)].split(", "))
                    for other, listed in PROBE.RUNTIME_API_ROUTES.items():
                        if entry not in listed and all(item.partition(".")[0] != entry for item in listed):
                            self.assertNotIn(entry, PROBE._runtime_api_missing(bpy, (other,)))

    def test_a_missing_type_is_named_once(self):
        """A removed node type is reported by its type name, not once per property or enum item of it."""
        bpy = fake_bpy(PROBE.RUNTIME_API_ROUTES, missing=("GeometryNodeSetMeshNormal",))
        self.assertEqual(["GeometryNodeSetMeshNormal"],
                         PROBE._runtime_api_missing(bpy, ("reflectedFaces", "normalTransport")))
        with self.assertRaisesRegex(ValueError, r"uses: GeometryNodeSetMeshNormal\. No scene data"):
            PROBE._runtime_api_require(bpy, ("normalTransport",), ValueError)

    def test_a_missing_enum_item_or_function_is_named(self):
        """Matrix index switching and image packing are checked as an enum item and a function."""
        bpy = fake_bpy(PROBE.RUNTIME_API_ROUTES,
                       missing=("GeometryNodeIndexSwitch.data_type=MATRIX", "Image.pack()"))
        self.assertEqual(["GeometryNodeIndexSwitch.data_type=MATRIX"],
                         PROBE._runtime_api_missing(bpy, ("normalTransport",)))
        self.assertEqual(["Image.pack()"], PROBE._runtime_api_missing(bpy, ("ordinary",)))
        self.assertEqual(["Image.pack()", "GeometryNodeIndexSwitch.data_type=MATRIX"],
                         PROBE._runtime_api_missing(bpy, ("ordinary", "normalTransport")))

    def test_routes_check_only_their_own_entries(self):
        """An ordinary import does not need the sampler's evaluated corner normals."""
        bpy = fake_bpy(PROBE.RUNTIME_API_ROUTES, missing=("Mesh.corner_normals",))
        PROBE._runtime_api_require(bpy, ("ordinary", "matrixControllers"), ValueError)
        with self.assertRaisesRegex(ValueError, r"Mesh\.corner_normals"):
            PROBE._runtime_api_require(bpy, ("savedPoseSampler",), ValueError)

    def test_a_version_below_5_0_is_refused_before_the_api_is_read(self):
        """The floor is the only version rule; it is checked first, even when every listed API is present."""
        for version in ((4, 5, 0), (4, 99, 99), (2, 93, 0)):
            with self.subTest(version=version):
                bpy = fake_bpy(PROBE.RUNTIME_API_ROUTES, version, b"0123456789ab")
                with self.assertRaises(ValueError) as raised:
                    PROBE._runtime_api_require(bpy, ("ordinary",), ValueError)
                self.assertEqual("Blender 5.0.0 or newer is required; running %s (build 0123456789ab). No scene "
                                 "data has been created." % ".".join(map(str, version)), str(raised.exception))

    def test_the_build_hash_is_reported_as_plain_text(self):
        """Bytes and text are decoded; an absent, empty or malformed build is reported as unknown."""
        for build, expected in [(b"02f0899d78e3", "02f0899d78e3"), ("b70da489d7f4", "b70da489d7f4"),
                                (b"", "unknown"), (None, "unknown"), (b"\xff\xfe", "unknown"), ("a b", "unknown"),
                                ("x" * 65, "unknown")]:
            with self.subTest(build=build):
                self.assertEqual(expected, PROBE._runtime_api_build_hash(SimpleNamespace(
                    app=SimpleNamespace(version=(5, 3, 0), build_hash=build))))
        self.assertEqual("unknown", PROBE._runtime_api_build_hash(SimpleNamespace(app=SimpleNamespace())))

    def test_static_enum_items_are_read_without_the_dynamic_callback(self):
        """A class-level enum is read from its static items; dynamic items are a fallback only without them."""

        class Dynamic(dict):
            """Items that may only be generated for an owning instance."""

            def get(self, key, default=None):
                raise AssertionError("The dynamic item callback was requested without an instance.")

        prop = SimpleNamespace(enum_items_static={"MATRIX": object()}, enum_items=Dynamic())
        rna = SimpleNamespace(properties={"data_type": prop}, functions={})
        self.assertTrue(PROBE._runtime_api_has(rna, "data_type=MATRIX"))
        self.assertFalse(PROBE._runtime_api_has(rna, "data_type=GEOMETRY"))
        legacy = SimpleNamespace(properties={"data_type": SimpleNamespace(enum_items={"MATRIX": object()})},
                                 functions={})
        self.assertTrue(PROBE._runtime_api_has(legacy, "data_type=MATRIX"))
        self.assertFalse(PROBE._runtime_api_has(SimpleNamespace(properties={"mode": SimpleNamespace()},
                                                                functions={}), "mode=FREE"))

    def test_the_normal_installer_accepts_5_1_and_5_3_with_its_graph_api_present(self):
        """The former exact 5.1.1 check is gone: 5.1.0, 5.1.1 and 5.3.0 reach object admission."""
        for version in ((5, 1, 0), (5, 1, 1), (5, 3, 0)):
            with self.subTest(version=version):
                module = _transport(fake_bpy(PROBE.RUNTIME_API_ROUTES, version))
                self.assertFalse(hasattr(module, "SUPPORTED_BLENDER_VERSION"))
                self.assertEqual(("normalTransport",), module.NORMAL_TRANSPORT_ROUTES)
                with self.assertRaisesRegex(module.SkinNormalError, "requires a mesh object and an armature object"):
                    _install(module)

    def test_the_normal_installer_refuses_a_missing_graph_api_or_an_old_blender(self):
        """Refusals carry the installer's own error type and name the missing entry or the floor."""
        module = _transport(fake_bpy(PROBE.RUNTIME_API_ROUTES, (5, 3, 0),
                                     missing=("GeometryNodeIndexSwitch.data_type=MATRIX",)))
        with self.assertRaisesRegex(module.SkinNormalError, r"GeometryNodeIndexSwitch\.data_type=MATRIX"):
            _install(module)
        module = _transport(fake_bpy(PROBE.RUNTIME_API_ROUTES, (4, 5, 0)))
        with self.assertRaisesRegex(module.SkinNormalError, r"Blender 5\.0\.0 or newer is required; running 4\.5\.0"):
            _install(module)


if __name__ == "__main__":
    unittest.main()
