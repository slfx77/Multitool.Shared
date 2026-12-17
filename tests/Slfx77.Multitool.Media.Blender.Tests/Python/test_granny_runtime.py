# SPDX-License-Identifier: 0BSD
"""Exercise actual importer runtime admission before scene construction, without starting Blender."""

import ast
from importer_sources import parse_source
import io
from pathlib import Path
import re
import types
import unittest

from runtime_api_fakes import fake_bpy


def _load(version=(5, 1, 1), build=b"b70da489d7f4", missing=()):
    """Load the real gate, its API probe and import ordering, replacing only Blender's RNA, identity and I/O."""
    path = Path(__file__).resolve().parents[3] / "src/Slfx77.Multitool.Media.Blender/Python/import_model.py"
    parsed = parse_source(path)
    names = {"_construction_version", "PackageError", "_require_runtime_api", "_require_runtime_routes",
             "_runtime_api_package_routes", "_runtime_api_require", "_runtime_api_missing", "_runtime_api_has",
             "_runtime_api_lookup", "_runtime_api_identity", "_runtime_api_build_hash", "_require_blender_version",
             "_import"}
    constants = {"MINIMUM_BLENDER", "RUNTIME_API_ROUTES", "_RUNTIME_API_BUILD_HASH"}
    selected = [node for node in parsed.body if isinstance(node, (ast.FunctionDef, ast.ClassDef)) and node.name in names]
    assigned = [node for node in parsed.body if isinstance(node, ast.Assign)
                and all(isinstance(target, ast.Name) and target.id in constants for target in node.targets)]
    if {node.name for node in selected} != names or len(assigned) != len(constants):
        raise AssertionError("The importer runtime admission, API probe or execution seam is missing.")
    stderr = io.StringIO()
    namespace = {"re": re, "sys": types.SimpleNamespace(stderr=stderr, exit=_exit)}
    exec(compile(ast.Module(body=assigned + selected, type_ignores=[]), str(path), "exec"), namespace)
    namespace["bpy"] = fake_bpy(namespace["RUNTIME_API_ROUTES"], version, build, missing)
    namespace["stderr"] = stderr
    return namespace


def _exit(code):
    """Stand in for sys.exit so the exit code is observable."""
    raise SystemExit(code)


def _manifest():
    """Retain the existing typed source metadata discriminator without a new package field."""
    return {"animations": [{"metadata": {"channels": [{"interpolation": "Granny1Srt", "grannySrt": {"version": 1}}]}}]}


def _transported():
    """A typed source whose primitive also declares original normal influences, so the normal graph is needed."""
    return dict(_manifest(), meshes=[{"primitives": [{"normalInfluences": {"influencesPerVertex": 4}}]}])


class GrannyRuntimeTests(unittest.TestCase):
    """Verify the minimum-version and Blender API branches through the production functions."""

    def test_measured_runtime_is_accepted(self):
        """The measured release version and source build fingerprint admit typed channels."""
        module = _load()
        self.assertEqual(((5, 1, 1), "5.1.1", "b70da489d7f4"), module["_require_runtime_api"](_manifest()))

    def test_other_patch_or_build_is_accepted(self):
        """Another patch, minor or build at or above 5.0 is accepted; the saved file is measured, not the build."""
        for version, build, text in [((5, 1, 0), b"b70da489d7f4", "b70da489d7f4"),
                                     ((5, 1, 2), b"b70da489d7f4", "b70da489d7f4"),
                                     ((5, 1, 1), b"unknown", "unknown"), ((5, 2, 0), b"b70da489d7f4", "b70da489d7f4"),
                                     ((5, 3, 0), b"02f0899d78e3", "02f0899d78e3"), ((5, 0, 0), b"", "unknown")]:
            with self.subTest(version=version, build=build):
                module = _load(version, build)
                self.assertEqual((version, ".".join(map(str, version)), text),
                                 module["_require_runtime_api"](_manifest()))

    def test_a_version_below_5_0_is_refused(self):
        """The only version rule left is the declared minimum: the probe refuses and main exits with code 2."""
        module = _load((4, 5, 0), b"0123456789ab")
        with self.assertRaisesRegex(module["PackageError"], r"Blender 5\.0\.0 or newer is required; running 4\.5\.0"):
            module["_require_runtime_api"](_manifest())
        with self.assertRaises(SystemExit) as raised:
            module["_require_blender_version"]()
        self.assertEqual(2, raised.exception.code)
        self.assertIn("Blender 5.0.0 or newer is required; running 4.5.0", module["stderr"].getvalue())
        _load((5, 0, 0))["_require_blender_version"]()

    def test_ordinary_packages_keep_existing_policy(self):
        """An ordinary package needs only the ordinary API; a normal-transport API it does not use is not required."""
        module = _load((5, 2, 0), b"future")
        module["_require_runtime_api"]({"animations": [{"metadata": {"channels": [{"interpolation": "Linear"}]}}]})
        module = _load((5, 3, 0), missing=("GeometryNodeIndexSwitch.data_type=MATRIX",))
        module["_require_runtime_api"]({"animations": [{"metadata": {"channels": [{"interpolation": "Linear"}]}}]})
        with self.assertRaisesRegex(module["PackageError"], r"GeometryNodeIndexSwitch\.data_type=MATRIX"):
            module["_require_runtime_api"](_transported())

    def test_measured_root_requires_the_matrix_controller_api_without_typed_animation(self):
        """A version-sixteen static root measurement needs its native API, not the pinned native build."""
        for version in (16, 17):
            _load()["_require_runtime_api"]({"packageVersion": version})
            _load((5, 1, 1), b"different")["_require_runtime_api"]({"packageVersion": version})
            module = _load((5, 3, 0), missing=("PoseBone.matrix_channel",))
            with self.subTest(version=version), self.assertRaisesRegex(module["PackageError"],
                                                                       r"lacks .*PoseBone\.matrix_channel"):
                module["_require_runtime_api"]({"packageVersion": version})

    def test_routes_follow_the_package_declarations(self):
        """Each declaration adds the route whose API it uses; nothing reads the running Blender's version."""
        routes = _load()["_runtime_api_package_routes"]
        self.assertEqual(("ordinary",), routes({"packageVersion": 2}))
        self.assertEqual(("ordinary", "matrixControllers"), routes(_manifest()))
        self.assertEqual(("ordinary", "matrixControllers"), routes({"packageVersion": 16}))
        self.assertEqual(("ordinary", "matrixControllers"), routes({"nodes": [{"worldComposition": "Granny1Pc53"}]}))
        self.assertEqual(("ordinary", "matrixControllers", "normalTransport"), routes(_transported()))
        self.assertEqual(("ordinary", "reflectedFaces"), routes({"packageVersion": 5, "reflectedFaces": {}}))
        self.assertEqual(("ordinary", "directActions", "normalTransport"),
                         routes({"packageType": "multitool.blender-direct-rig/1", "packageVersion": 20,
                                 "meshes": [{"primitives": [{"normalInfluences": {}}]}]}))

    def test_execution_gate_precedes_scene_data_and_closes_package(self):
        """A Blender lacking a needed API cannot create Blender data before the probe refuses it by name."""
        module = _load((5, 1, 0), missing=("GeometryNodeSetMeshNormal",))
        events = []

        class Package:
            """Expose the package read/close boundary without pretending to evaluate Blender data."""
            def __init__(self, _):
                events.append("open")

            def read_manifest(self):
                return _transported()

            def close(self):
                events.append("close")

        def unexpected(*_args, **_kwargs):
            raise AssertionError("Incompatible Blender reached scene or temporary-output construction.")

        module.update(Package=Package, _check_manifest=lambda _: events.append("validated"),
                      _check_source_carrier_budget=lambda _: events.append("carrier-bounds"),
                      _check_source_snapshot=lambda *_: events.append("source-snapshot"),
                      _read_document_scenes=lambda *_: events.append("scene-header"),
                      read_document_geometry=unexpected,
                      tempfile=types.SimpleNamespace(TemporaryDirectory=unexpected),
                      _BuildContext=unexpected, _build=unexpected, _save=unexpected, _summary=unexpected)
        with self.assertRaisesRegex(module["PackageError"],
                                    r"lacks the Blender API this export uses: GeometryNodeSetMeshNormal\. "
                                    r"No scene data has been created"):
            module["_import"]("input.zip", "output.blend")
        self.assertEqual(["open", "carrier-bounds", "validated", "source-snapshot", "scene-header", "close"], events)


if __name__ == "__main__":
    unittest.main()
