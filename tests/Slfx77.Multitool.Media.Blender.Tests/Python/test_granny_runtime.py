# SPDX-License-Identifier: 0BSD
"""Exercise actual importer runtime admission before scene construction, without starting Blender."""

import ast
from importer_sources import parse_source
from pathlib import Path
import types
import unittest


def _load(version=(5, 1, 1), build=b"b70da489d7f4"):
    """Load the real gate and import ordering, replacing only Blender's runtime identity and I/O boundaries."""
    path = Path(__file__).resolve().parents[3] / "src/Slfx77.Multitool.Media.Blender/Python/import_model.py"
    parsed = parse_source(path)
    names = {"_construction_version", "PackageError", "_require_granny_srt_runtime", "_import"}
    selected = [node for node in parsed.body if isinstance(node, (ast.FunctionDef, ast.ClassDef)) and node.name in names]
    if {node.name for node in selected} != names:
        raise AssertionError("The importer runtime admission or execution seam is missing.")
    namespace = {"bpy": types.SimpleNamespace(app=types.SimpleNamespace(
        version=version, version_string=".".join(map(str, version)), build_hash=build))}
    exec(compile(ast.Module(body=selected, type_ignores=[]), str(path), "exec"), namespace)
    return namespace


def _manifest():
    """Retain the existing typed source metadata discriminator without a new package field."""
    return {"animations": [{"metadata": {"channels": [{"interpolation": "Granny1Srt", "grannySrt": {"version": 1}}]}}]}


class GrannyRuntimeTests(unittest.TestCase):
    """Verify qualified and incompatible runtime branches through the production function."""

    def test_exact_runtime_is_accepted(self):
        """The measured release version and source build fingerprint admit typed channels."""
        module = _load()
        module["_require_granny_srt_runtime"](_manifest())

    def test_other_patch_or_build_is_refused(self):
        """A matching major/minor or a same-version custom source build is insufficient."""
        for version, build in [((5, 1, 0), b"b70da489d7f4"), ((5, 1, 2), b"b70da489d7f4"),
                               ((5, 1, 1), b"unknown"), ((5, 2, 0), b"b70da489d7f4")]:
            with self.subTest(version=version, build=build):
                module = _load(version, build)
                with self.assertRaisesRegex(module["PackageError"], "5.1.1.*b70da489d7f4"):
                    module["_require_granny_srt_runtime"](_manifest())

    def test_ordinary_packages_keep_existing_policy(self):
        """The extra gate does not alter the independent general minimum-version policy."""
        module = _load((5, 2, 0), b"future")
        module["_require_granny_srt_runtime"]({"animations": [{"metadata": {"channels": [{"interpolation": "Linear"}]}}]})

    def test_measured_root_requires_the_exact_runtime_without_typed_animation(self):
        """A version-sixteen static root measurement is conditional on the pinned native build too."""
        for version in (16, 17):
            _load()["_require_granny_srt_runtime"]({"packageVersion": version})
            module = _load((5, 1, 1), b"different")
            with self.subTest(version=version), self.assertRaisesRegex(module["PackageError"], "5.1.1.*b70da489d7f4"):
                module["_require_granny_srt_runtime"]({"packageVersion": version})

    def test_execution_gate_precedes_scene_data_and_closes_package(self):
        """A metadata-only candidate cannot create Blender data before its runtime fingerprint is checked."""
        module = _load((5, 1, 0))
        events = []

        class Package:
            """Expose the package read/close boundary without pretending to evaluate Blender data."""
            def __init__(self, _):
                events.append("open")

            def read_manifest(self):
                return _manifest()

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
        with self.assertRaisesRegex(module["PackageError"], "No scene data has been created"):
            module["_import"]("input.zip", "output.blend")
        self.assertEqual(["open", "carrier-bounds", "validated", "source-snapshot", "scene-header", "close"], events)


if __name__ == "__main__":
    unittest.main()
